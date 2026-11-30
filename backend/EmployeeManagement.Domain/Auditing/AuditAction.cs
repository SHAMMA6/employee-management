namespace EmployeeManagement.Domain.Auditing;

/// <summary>Audited actions (spec §9, PLAN §8 S11). Stored as a string.</summary>
public enum AuditAction
{
    Created,
    Updated,
    Deleted,
    Activated,
    Deactivated,
    RoleChanged,
    PasswordReset,
    SignatureChanged,
    SignatureRemoved,
    AttendanceCorrected,
}
