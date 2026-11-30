using EmployeeManagement.Domain.Employees;

namespace EmployeeManagement.Tests.Integration.Fixtures;

internal static class TestData
{
    public const string NationalId = "784-1990-1234567-1";
    public const string NormalizedNationalId = "784199012345671";

    public static Employee NewEmployee(string nationalId = NationalId, string firstName = "Sara", string lastName = "Ahmed") =>
        Employee.Create(firstName, lastName, "+971501234567", nationalId, new DateOnly(1990, 1, 15));

    public static string UniqueNationalId() => $"T{Guid.NewGuid():N}"[..15].ToUpperInvariant();
}
