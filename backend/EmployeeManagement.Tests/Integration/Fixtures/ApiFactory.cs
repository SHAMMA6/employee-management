using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>
/// The real API in-process (environment <c>Testing</c>) over the fixture's SQL Server database and clock. The fixture
/// migrates and seeds, so the API's startup initializer is off. Test-only endpoints from this assembly are added.
/// </summary>
public sealed class ApiFactory(SqlServerDatabaseFixture database) : WebApplicationFactory<Program>
{
    /// <summary>Test-only signing key (≥ 32 bytes). Never used outside tests.</summary>
    public const string SigningKey = "integration-tests-only-signing-key-0123456789-ABCDEFGHIJ";

    public HttpClient CreateApiClient() => CreateApiClient(this);

    /// <summary>HTTPS base address (the refresh cookie is Secure) and manual cookie handling, so tests see every Set-Cookie.</summary>
    public static HttpClient CreateApiClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = database.ConnectionString,
            ["Jwt:SigningKey"] = SigningKey,
            ["Signatures:StoragePath"] = database.SignatureStoragePath,
            ["Seed:AdminPassword"] = SqlServerDatabaseFixture.AdminPassword,
            ["Seed:DemoUserPassword"] = SqlServerDatabaseFixture.DemoUserPassword,
            ["Database:ApplyMigrationsOnStartup"] = "false",
            ["Database:SeedOnStartup"] = "false",
            ["Security:EnforceHttps"] = "false",
            ["RateLimiting:LoginPermitsPerMinute"] = "1000",
            ["RateLimiting:AttendancePermitsPerMinute"] = "1000",
        }));
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(database.Clock));
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);
        });
    }
}
