using EmployeeManagement.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace EmployeeManagement.Infrastructure.Persistence.Repositories;

/// <summary>
/// The change tracker (and the queued audit entries) as they were before a transaction started. When an attempt fails or
/// is rolled back, <see cref="Restore"/> puts the context back in that state, so a retry by the execution strategy replays
/// the work against exactly what the database still holds: entities created by the failed attempt are dropped, entities
/// that existed before get their pre-attempt values, states and original values (RowVersion) back.
/// </summary>
/// <remarks>
/// Needed because one transaction can contain several <c>SaveChanges</c> calls (ours and ASP.NET Core Identity's, which
/// <c>UserManager</c> issues itself). Each of them accepts its changes, so after a rollback the context would otherwise
/// believe those changes were stored: a retried update would be skipped (nothing looks modified) while reporting success.
/// </remarks>
internal sealed class ChangeTrackerSnapshot
{
    private readonly DbContext _context;
    private readonly AuditScope _auditScope;
    private readonly IReadOnlyList<PendingAuditEntry> _pendingAudit;
    private readonly List<EntrySnapshot> _entries;

    private ChangeTrackerSnapshot(DbContext context, AuditScope auditScope)
    {
        _context = context;
        _auditScope = auditScope;
        _pendingAudit = auditScope.PeekPending();

        context.ChangeTracker.DetectChanges();
        _entries = context.ChangeTracker.Entries().Select(EntrySnapshot.Capture).ToList();
    }

    public static ChangeTrackerSnapshot Capture(DbContext context, AuditScope auditScope) => new(context, auditScope);

    public void Restore()
    {
        var known = new HashSet<object>(_entries.Select(e => e.Entity), ReferenceEqualityComparer.Instance);
        foreach (var entry in _context.ChangeTracker.Entries().Where(e => !known.Contains(e.Entity)).ToList())
        {
            entry.State = EntityState.Detached;
        }

        foreach (var snapshot in _entries)
        {
            snapshot.RestoreInto(_context.Entry(snapshot.Entity));
        }

        _auditScope.RestorePending(_pendingAudit);
    }

    private sealed record EntrySnapshot(
        object Entity,
        EntityState State,
        PropertyValues Current,
        PropertyValues? Original,
        IReadOnlySet<string> Modified,
        IReadOnlySet<string> Temporary)
    {
        public static EntrySnapshot Capture(EntityEntry entry) => new(
            entry.Entity,
            entry.State,
            entry.CurrentValues.Clone(),
            entry.State == EntityState.Added ? null : entry.OriginalValues.Clone(),
            entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name).ToHashSet(StringComparer.Ordinal),
            entry.Properties.Where(p => p.IsTemporary).Select(p => p.Metadata.Name).ToHashSet(StringComparer.Ordinal));

        public void RestoreInto(EntityEntry entry)
        {
            entry.State = State; // re-attaches the entity if the attempt detached it
            entry.CurrentValues.SetValues(Current);

            if (State is EntityState.Unchanged or EntityState.Modified)
            {
                foreach (var property in entry.Properties.Where(p => !p.Metadata.IsPrimaryKey()))
                {
                    property.IsModified = Modified.Contains(property.Metadata.Name);
                }
            }

            if (Original is not null)
            {
                entry.OriginalValues.SetValues(Original);
            }

            foreach (var name in Temporary)
            {
                entry.Property(name).IsTemporary = true;
            }

            if (State != EntityState.Modified)
            {
                entry.State = State;
            }
        }
    }
}
