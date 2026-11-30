using System.Net;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace EmployeeManagement.Tests.Integration.Security;

/// <summary>Cross-cutting security behavior (PLAN §8): headers, error leakage, rate limiting, health.</summary>
public sealed class PlatformTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/api/test/protected")]
    public async Task SecurityHeaders_ArePresentOnSuccessAndErrorResponses(string path)
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.GetAsync(client, path, accessToken: null);

        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().Equal("no-referrer");
        response.Headers.Contains("Permissions-Policy").Should().BeTrue();
        response.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("frame-ancestors 'none'");
    }

    [Fact]
    public async Task UnhandledException_Returns500ProblemWithoutInternalDetails()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.GetAsync(client, "/api/test/boom", accessToken: null);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain(TestEndpointsController.SecretDetail).And.NotContain("InvalidOperationException").And.NotContain(" at ");
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("server_error");
        problem.GetProperty("detail").GetString().Should().Be("An unexpected error occurred.");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    [Fact]
    public async Task HealthReady_WithReachableDatabase_ReturnsHealthy()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.GetAsync(client, "/health/ready", accessToken: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task Login_SixthAttemptWithinAMinute_Returns429WithRetryAfter()
    {
        await using var limited = Fixture.Api.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:LoginPermitsPerMinute"] = "5",
            })));
        using var client = ApiFactory.CreateApiClient(limited);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var allowed = await AuthApi.LoginAsync(client, "nobody", "Wrong-Pa55!");
            allowed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var sixth = await AuthApi.LoginAsync(client, "nobody", "Wrong-Pa55!");

        sixth.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        sixth.Headers.RetryAfter.Should().NotBeNull();
        var problem = await AuthApi.ProblemAsync(sixth);
        problem.GetProperty("code").GetString().Should().Be("rate_limited");
        problem.GetProperty("detail").GetString().Should().Be("Too many requests. Please wait and try again.");
    }
}
