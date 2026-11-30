namespace EmployeeManagement.Domain.Common;

/// <summary>
/// An entity whose create/update stamps are set by the persistence layer and whose changes are written to the audit trail.
/// </summary>
public interface IAuditedEntity
{
    DateTime CreatedAtUtc { get; }

    Guid CreatedByUserId { get; }

    DateTime? UpdatedAtUtc { get; }

    Guid? UpdatedByUserId { get; }
}
