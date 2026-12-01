using EmployeeManagement.Application;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Infrastructure;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Infrastructure.Persistence.Seeding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Respawn;
using Respawn.Graph;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>
/// One real SQL Server database per test run (PLAN §10, D-24): LocalDB by default, or the server in <c>EMS_TEST_SQL</c>.
/// Migrated once; Respawn empties it between tests and the baseline (roles + admin) is seeded again. Dropped at the end.
/// </summary>
public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    /// <summary>Test-only credentials for a throwaway database.</summary>
    public const string AdminPassword = "Fixture-Admin-Pa55!";
    public const string DemoUserPassword = "Fixture-Demo-Pa55!";

    /// <summary>Wednesday 2 December 2026, 08:00 in Dubai (UTC+4).</summary>
    public static readonly DateTimeOffset DefaultUtcNow = new(2026, 12, 2, 4, 0, 0, TimeSpan.Zero);

    private const string LocalDbServer = @"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True";
    private Respawner? _respawner;
    private ApiFactory? _api;

    public SqlServerDatabaseFixture()
    {
        var server = Environment.GetEnvironmentVariable("EMS_TEST_SQL");
        ConnectionString = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server) ? LocalDbServer : server)
        {
            InitialCatalog = $"EMS_Tests_{Guid.NewGuid():N}",
        }.ConnectionString;

        Services = CreateServices();
    }

    public string ConnectionString { get; }

    /// <summary>Per-run temporary folder for signature files; deleted at the end.</summary>
    public string SignatureStoragePath { get; } = Path.Combine(Path.GetTempPath(), $"ems-tests-signatures-{Guid.NewGuid():N}");

    public TestClock Clock { get; } = new(DefaultUtcNow);

    public TestCurrentUser CurrentUser { get; } = new();

    public ServiceProvider Services { get; }

    /// <summary>The real API (in-process) over the same database and clock. Created on first use.</summary>
    public ApiFactory Api => _api ??= new ApiFactory(this);

    public AsyncServiceScope CreateScope() => Services.CreateAsyncScope();

    /// <summary>A separate container over the same database, e.g. with demo data switched on or an extra EF interceptor.</summary>
    public ServiceProvider CreateServices(
        IReadOnlyDictionary<string, string?>? overrides = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = ConnectionString,
            ["Attendance:WorkingDays:0"] = "Monday",
            ["Attendance:WorkingDays:1"] = "Tuesday",
            ["Attendance:WorkingDays:2"] = "Wednesday",
            ["Attendance:WorkingDays:3"] = "Thursday",
            ["Attendance:WorkingDays:4"] = "Friday",
            ["Jwt:SigningKey"] = ApiFactory.SigningKey,
            ["Signatures:StoragePath"] = SignatureStoragePath,
            ["Seed:AdminPassword"] = AdminPassword,
            ["Seed:AdminMustChangePassword"] = "false",
            ["Seed:DemoData"] = "false",
            ["Seed:DemoUserPassword"] = DemoUserPassword,
        };
        foreach (var (key, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddApplication(configuration);
        services.AddInfrastructure(configuration);
        services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
        services.AddSingleton<ICurrentUser>(CurrentUser);
        configureServices?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public async Task InitializeAsync()
    {
        await using (var scope = CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            TablesToIgnore = [new Table("__EFMigrationsHistory")],
        });

        await SeedBaselineAsync();
    }

    /// <summary>Empties every table, resets the clock and the caller, then seeds roles and the admin again.</summary>
    public async Task ResetAsync()
    {
        Clock.SetUtcNow(DefaultUtcNow);
        CurrentUser.SignOut();

        await using (var connection = new SqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await _respawner!.ResetAsync(connection);
        }

        await SeedBaselineAsync();
    }

    public async Task DisposeAsync()
    {
        if (_api is not null)
        {
            await _api.DisposeAsync();
        }

        await using (var scope = CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }

        await Services.DisposeAsync();
        if (Directory.Exists(SignatureStoragePath))
        {
            Directory.Delete(SignatureStoragePath, recursive: true);
        }
    }

    private async Task SeedBaselineAsync()
    {
        await using var scope = CreateScope();
        await scope.ServiceProvider.GetRequiredService<DbInitializer>().SeedAsync(CancellationToken.None);
    }
}
