using EmployeeManagement.Application.Common;

namespace EmployeeManagement.Application.Employees;

/// <summary>Employee errors with their exact messages (PLAN §6.4).</summary>
public static class EmployeeErrors
{
    public static readonly Error NotFound = Error.NotFound("employee.not_found", "Employee not found.");

    public static readonly Error NationalIdTaken =
        Error.Conflict("employee.national_id_taken", "An employee with this National ID already exists.", "nationalId");

    public static readonly Error EmailTaken = Error.Conflict("employee.email_taken", "This email is already in use.", "email");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("employee.concurrency_conflict", "This employee was changed by someone else. Reload and try again.");

    public static readonly Error LastAdmin = Error.Conflict("employee.last_admin", "At least one active administrator is required.");

    public static readonly Error CannotModifySelf =
        Error.Conflict("employee.cannot_modify_self", "You cannot delete or deactivate your own account.");

    public static readonly Error AccountMissing =
        Error.Conflict("employee.account_missing", "This employee has no user account.");
}
