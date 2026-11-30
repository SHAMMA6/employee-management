namespace EmployeeManagement.Infrastructure.Persistence;

/// <summary>Startup database behavior (appsettings section <c>Database</c>).</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply EF migrations at startup (Development/Demo). Production uses the idempotent SQL script instead.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }

    /// <summary>Run the idempotent seeder at startup: roles, the admin account and, when enabled, demo data.</summary>
    public bool SeedOnStartup { get; set; } = true;
}
