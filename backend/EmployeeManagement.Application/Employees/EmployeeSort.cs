namespace EmployeeManagement.Application.Employees;

/// <summary>
/// The only sort keys the employee list accepts (PLAN §8 S10: no dynamic SQL). The query maps each key to an expression and
/// always adds the employee ID as a tiebreaker so pages are stable.
/// </summary>
public static class EmployeeSort
{
    public const string EmployeeNumber = "employeeNumber";
    public const string FirstName = "firstName";
    public const string LastName = "lastName";
    public const string Email = "email";
    public const string PhoneNumber = "phoneNumber";
    public const string DateOfBirth = "dateOfBirth";
    public const string CreatedAtUtc = "createdAtUtc";
    public const string IsActive = "isActive";

    /// <summary>Default: last name, then first name.</summary>
    public const string Default = LastName;

    public static readonly IReadOnlyList<string> Fields =
        [EmployeeNumber, FirstName, LastName, Email, PhoneNumber, DateOfBirth, CreatedAtUtc, IsActive];

    public static bool IsAllowed(string? sortBy) =>
        sortBy is null || Fields.Contains(sortBy, StringComparer.OrdinalIgnoreCase);

    /// <summary>The canonical key for a requested value (case-insensitive), or the default.</summary>
    public static string Resolve(string? sortBy) =>
        Fields.FirstOrDefault(f => string.Equals(f, sortBy, StringComparison.OrdinalIgnoreCase)) ?? Default;
}
