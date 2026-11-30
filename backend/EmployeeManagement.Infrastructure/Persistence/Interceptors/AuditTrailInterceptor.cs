using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Domain.Common;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EmployeeManagement.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Writes <see cref="AuditLog"/> rows for changes to <see cref="IAuditedEntity"/> entities and for entries queued on
/// <see cref="IAuditScope"/>, in the same save (so they commit atomically). Only changed fields are recorded, and National
/// IDs are masked (PLAN §8 S9/S11).
/// </summary>
internal sealed class AuditTrailInterceptor(AuditScope scope, ICurrentUser currentUser, TimeProvider timeProvider)
    : SaveChangesInterceptor
{
    private static readonly HashSet<string> IgnoredProperties =
    [
        nameof(EntityBase.Id),
        nameof(Employee.RowVersion),
        nameof(IAuditedEntity.CreatedAtUtc),
        nameof(IAuditedEntity.CreatedByUserId),
        nameof(IAuditedEntity.UpdatedAtUtc),
        nameof(IAuditedEntity.UpdatedByUserId),
        nameof(ISoftDeletable.DeletedAtUtc),
        nameof(ISoftDeletable.DeletedByUserId),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new JsonStringEnumConverter() },
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        WriteAuditLogs(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        WriteAuditLogs(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    internal static string? Serialize(IReadOnlyDictionary<string, object?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return null;
        }

        var masked = values.ToDictionary(
            pair => pair.Key,
            pair => IsNationalId(pair.Key) ? NationalIdMasker.Mask(Convert.ToString(pair.Value, CultureInfo.InvariantCulture)) : pair.Value);
        return JsonSerializer.Serialize(masked, JsonOptions);
    }

    private static bool IsNationalId(string propertyName) =>
        propertyName.Equals(nameof(Employee.NationalId), StringComparison.OrdinalIgnoreCase);

    private void WriteAuditLogs(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var pending = scope.TakePending();
        if (scope.IsSuppressed)
        {
            return;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var logs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries<IAuditedEntity>().ToList())
        {
            if (Describe(entry) is not { } change)
            {
                continue;
            }

            logs.Add(AuditLog.Create(
                currentUser.UserId,
                scope.ActionOverride ?? change.Action,
                entry.Metadata.ClrType.Name,
                KeyOf(entry),
                Serialize(change.OldValues),
                Serialize(change.NewValues),
                currentUser.IpAddress,
                nowUtc));
        }

        logs.AddRange(pending.Select(entry => AuditLog.Create(
            currentUser.UserId,
            entry.Action,
            entry.EntityName,
            entry.EntityId,
            Serialize(entry.OldValues),
            Serialize(entry.NewValues),
            currentUser.IpAddress,
            nowUtc)));

        if (logs.Count > 0)
        {
            context.AddRange(logs);
        }
    }

    private static EntityChange? Describe(EntityEntry entry)
    {
        switch (entry.State)
        {
            case EntityState.Added:
                var created = entry.Properties
                    .Where(p => !IgnoredProperties.Contains(p.Metadata.Name) && p.Metadata.GetDefaultValueSql() is null)
                    .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                return new EntityChange(AuditAction.Created, null, created);

            case EntityState.Deleted:
                var deleted = entry.Properties
                    .Where(p => !IgnoredProperties.Contains(p.Metadata.Name))
                    .ToDictionary(p => p.Metadata.Name, p => p.OriginalValue);
                return new EntityChange(AuditAction.Deleted, deleted, null);

            case EntityState.Modified:
                var changed = entry.Properties
                    .Where(p => p.IsModified && !IgnoredProperties.Contains(p.Metadata.Name) && !Equals(p.OriginalValue, p.CurrentValue))
                    .ToList();
                if (changed.Count == 0)
                {
                    return null;
                }

                return new EntityChange(
                    InferAction(entry, changed),
                    changed.ToDictionary(p => p.Metadata.Name, p => p.OriginalValue),
                    changed.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue));

            default:
                return null;
        }
    }

    private static AuditAction InferAction(EntityEntry entry, List<PropertyEntry> changed)
    {
        var names = changed.Select(p => p.Metadata.Name).ToHashSet(StringComparer.Ordinal);

        if (names.Contains(nameof(ISoftDeletable.IsDeleted)) && entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue is true)
        {
            return AuditAction.Deleted;
        }

        if (names.SetEquals([nameof(Employee.IsActive)]))
        {
            return entry.Property(nameof(Employee.IsActive)).CurrentValue is true ? AuditAction.Activated : AuditAction.Deactivated;
        }

        if (names.SetEquals([nameof(Employee.SignaturePath)]))
        {
            return entry.Property(nameof(Employee.SignaturePath)).CurrentValue is null
                ? AuditAction.SignatureRemoved
                : AuditAction.SignatureChanged;
        }

        return AuditAction.Updated;
    }

    private static string KeyOf(EntityEntry entry) =>
        string.Join(
            ',',
            entry.Metadata.FindPrimaryKey()!.Properties.Select(p =>
                Convert.ToString(entry.Property(p.Name).CurrentValue, CultureInfo.InvariantCulture)));

    private sealed record EntityChange(
        AuditAction Action,
        IReadOnlyDictionary<string, object?>? OldValues,
        IReadOnlyDictionary<string, object?>? NewValues);
}
