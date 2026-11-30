namespace EmployeeManagement.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeder settings (appsettings section <c>Seed</c>). Passwords are never committed: they come from user-secrets, the
/// Docker <c>.env</c> file or the environment (PLAN D-30).
/// </summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string AdminEmail { get; set; } = "admin@example.com";

    public string AdminPassword { get; set; } = string.Empty;

    public bool AdminMustChangePassword { get; set; } = true;

    /// <summary>Seed demo employees and attendance (Development/Demo only).</summary>
    public bool DemoData { get; set; }

    /// <summary>Shared password for demo employees, who do not have to change it.</summary>
    public string DemoUserPassword { get; set; } = string.Empty;

    /// <summary>Path of the demo data file; relative paths resolve against the application directory.</summary>
    public string DemoDataPath { get; set; } = "SeedData/demo-data.json";
}
