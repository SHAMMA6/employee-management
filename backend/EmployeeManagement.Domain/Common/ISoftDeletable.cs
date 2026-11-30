namespace EmployeeManagement.Domain.Common;

/// <summary>An entity that is never physically deleted; it is hidden by a global query filter instead (PLAN D-07).</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTime? DeletedAtUtc { get; }

    Guid? DeletedByUserId { get; }
}
