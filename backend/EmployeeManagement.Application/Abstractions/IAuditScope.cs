using EmployeeManagement.Domain.Auditing;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>
/// Adds meaning to the automatic audit trail (PLAN §4.3). Changes to audited entities are captured on save; this scope can
/// relabel them, suppress them (seeding), or queue explicit entries for actions that are not plain entity changes
/// (password reset, role change, attendance correction). Queued entries are written in the same save, so they commit
/// atomically with the change they describe. National IDs in the values are masked when written.
/// </summary>
public interface IAuditScope
{
    /// <summary>Records the next saved changes with <paramref name="action"/> instead of the inferred action.</summary>
    IDisposable OverrideAction(AuditAction action);

    /// <summary>Writes no audit rows until disposed. Used by the database seeder.</summary>
    IDisposable Suppress();

    /// <summary>Queues an explicit audit entry for the next save.</summary>
    void Record(
        AuditAction action,
        string entityName,
        string entityId,
        IReadOnlyDictionary<string, object?>? oldValues = null,
        IReadOnlyDictionary<string, object?>? newValues = null);
}
