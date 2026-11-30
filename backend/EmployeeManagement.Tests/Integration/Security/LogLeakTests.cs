using System.Collections.Concurrent;
using System.Net;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace EmployeeManagement.Tests.Integration.Security;

/// <summary>
/// PLAN §8 S9 log-leak test: with the shipped logging configuration, no log event (message, properties or exception) ever
/// contains a raw National ID, even when a duplicate insert hits the unique index.
/// </summary>
public sealed class LogLeakTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string NationalId = "784-1990-5555555-5";
    private const string Normalized = "784199055555555";

    [Fact]
    public async Task EmployeeLifecycle_NeverWritesTheRawNationalIdToTheLogs()
    {
        var sink = new CapturingSink();
        await using var factory = Fixture.Api.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(sink)));
        using var client = ApiFactory.CreateApiClient(factory);
        var admin = await AuthApi.SignInAsAdminAsync(client);

        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken, EmployeesApi.NewEmployee(nationalId: NationalId));
        using (var duplicate = await EmployeesApi.SendAsync(client, HttpMethod.Post, "/api/employees", admin.AccessToken, EmployeesApi.NewEmployee(nationalId: NationalId)))
        {
            duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var invalid = await EmployeesApi.SendAsync(client, HttpMethod.Post, "/api/employees", admin.AccessToken, EmployeesApi.NewEmployee(nationalId: NationalId + "!!")))
        {
            invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var search = await AuthApi.GetAsync(client, $"/api/employees?search={NationalId}", admin.AccessToken))
        {
            search.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var details = await AuthApi.GetAsync(client, $"/api/employees/{created.Employee.Id}", admin.AccessToken))
        {
            details.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var logs = sink.AllText;
        logs.Should().Contain("/api/employees", "the sink must actually capture the request logs");
        logs.Should().NotContain(Normalized).And.NotContain(NationalId).And.NotContain("1990 5555555");
    }

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<string> _events = new();

        public string AllText => string.Join(Environment.NewLine, _events);

        public void Emit(LogEvent logEvent)
        {
            using var writer = new StringWriter();
            logEvent.RenderMessage(writer);
            foreach (var (name, value) in logEvent.Properties)
            {
                writer.Write($" {name}={value}");
            }

            writer.Write($" {logEvent.Exception}");
            _events.Enqueue(writer.ToString());
        }
    }
}
