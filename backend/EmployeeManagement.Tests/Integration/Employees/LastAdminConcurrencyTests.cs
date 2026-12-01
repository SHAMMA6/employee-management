using System.Net;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Employees;

/// <summary>PLAN D-28 under concurrency: the last-admin guard must hold when two admins remove each other at the same time.</summary>
public sealed class LastAdminConcurrencyTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static readonly TimeSpan BarrierTimeout = TimeSpan.FromSeconds(3);

    [Fact]
    public async Task TwoAdmins_DeactivatingEachOtherConcurrently_ExactlyOneSucceedsAndOneActiveAdminRemains()
    {
        // Both requests are held right before the guard's admin count until both got there (or 3 s passed). Without
        // serialization both counts see the other admin and both requests succeed; with the roster lock the second request
        // cannot reach the count until the first one committed, so it sees the result.
        var armed = false;
        var arrived = 0;
        var bothArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrier = new CommandHookInterceptor(
            sql => Volatile.Read(ref armed) && sql.Contains("COUNT(*)", StringComparison.Ordinal) && sql.Contains("FROM [Users]", StringComparison.Ordinal),
            async (_, cancellationToken) =>
            {
                if (Interlocked.Increment(ref arrived) >= 2)
                {
                    bothArrived.TrySetResult();
                }

                try
                {
                    await bothArrived.Task.WaitAsync(BarrierTimeout, cancellationToken);
                }
                catch (TimeoutException)
                {
                    // The other request is waiting for the lock this one holds: carry on alone.
                }
            });

        await using var api = Fixture.Api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(barrier))));
        using var client = ApiFactory.CreateApiClient(api);

        var first = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, first.AccessToken, EmployeesApi.NewEmployee(role: "Admin"));
        var secondToken = await EmployeesApi.SignInNewEmployeeAsync(client, created);
        var firstEmployeeId = first.Body.User.EmployeeId!.Value;
        (await CountActiveAdminsAsync()).Should().Be(2);

        Volatile.Write(ref armed, true);
        var responses = await Task.WhenAll(
            EmployeesApi.SendAsync(client, HttpMethod.Patch, $"/api/employees/{created.Employee.Id}/status", first.AccessToken, new { isActive = false }),
            EmployeesApi.SendAsync(client, HttpMethod.Patch, $"/api/employees/{firstEmployeeId}/status", secondToken, new { isActive = false }));

        try
        {
            responses.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
            var refused = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
            var problem = await AuthApi.ProblemAsync(refused);
            problem.GetProperty("code").GetString().Should().Be("employee.last_admin");
            problem.GetProperty("detail").GetString().Should().Be("At least one active administrator is required.");
            (await CountActiveAdminsAsync()).Should().Be(1);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private async Task<int> CountActiveAdminsAsync()
    {
        await using var scope = Fixture.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IIdentityService>().CountOtherActiveAdminsAsync(Guid.Empty, CancellationToken.None);
    }
}
