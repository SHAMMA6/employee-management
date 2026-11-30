namespace EmployeeManagement.Infrastructure.Persistence.Seeding;

/// <summary>Shape of <c>database/seed-data/demo-data.json</c>.</summary>
internal sealed record DemoDataFile(DemoAttendanceSettings Attendance, IReadOnlyList<DemoEmployee> Employees);

internal sealed record DemoAttendanceSettings(
    int Weeks = 3,
    double AbsentRate = 0.1,
    double LateRate = 0.15,
    double MissingCheckOutRate = 0.04,
    int RandomSeed = 42);

internal sealed record DemoEmployee(
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string NationalId,
    DateOnly DateOfBirth,
    bool IsActive = true,
    bool HasSignature = false);
