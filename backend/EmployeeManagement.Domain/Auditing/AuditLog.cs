using EmployeeManagement.Domain.Common;

namespace EmployeeManagement.Domain.Auditing;

/// <summary>
/// One audit-trail row. <see cref="UserId"/> has no foreign key so audit rows outlive users. Values are JSON with
/// National IDs already masked.
/// </summary>
public sealed class AuditLog
{
    public const int ActionMaxLength = 50;
    public const int EntityNameMaxLength = 100;
    public const int EntityIdMaxLength = 50;
    public const int IpAddressMaxLength = 45;

    private AuditLog()
    {
    }

    public long Id { get; private set; }

    public Guid? UserId { get; private set; }

    public AuditAction Action { get; private set; }

    public string EntityName { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    public string? OldValues { get; private set; }

    public string? NewValues { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static AuditLog Create(
        Guid? userId,
        AuditAction action,
        string entityName,
        string entityId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        DateTime createdAtUtc) =>
        new()
        {
            UserId = userId,
            Action = action,
            EntityName = Guard.RequiredText(entityName, nameof(entityName), EntityNameMaxLength),
            EntityId = Guard.RequiredText(entityId, nameof(entityId), EntityIdMaxLength),
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = ipAddress is { Length: > IpAddressMaxLength } ? ipAddress[..IpAddressMaxLength] : ipAddress,
            CreatedAtUtc = Guard.Utc(createdAtUtc, nameof(createdAtUtc)),
        };
}
