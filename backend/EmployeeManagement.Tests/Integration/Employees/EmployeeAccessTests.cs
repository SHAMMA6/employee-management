using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;

namespace EmployeeManagement.Tests.Integration.Employees;

/// <summary>Spec §12 "Admin endpoints reject Employee-role users" and "Employees cannot retrieve another employee's data".</summary>
public sealed class EmployeeAccessTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    public static TheoryData<string, string> AdminRoutes => new()
    {
        { "GET", "/api/employees" },
        { "GET", "/api/employees/{id}" },
        { "POST", "/api/employees" },
        { "PUT", "/api/employees/{id}" },
        { "DELETE", "/api/employees/{id}" },
        { "PATCH", "/api/employees/{id}/status" },
        { "POST", "/api/employees/{id}/reset-password" },
        { "POST", "/api/employees/{id}/signature" },
        { "GET", "/api/employees/{id}/signature" },
        { "DELETE", "/api/employees/{id}/signature" },
    };

    [Theory]
    [MemberData(nameof(AdminRoutes))]
    public async Task EveryEmployeesRoute_AsEmployee_Returns403(string method, string route)
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var target = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        var employee = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        var employeeToken = (await AuthApi.SignInAsync(client, employee.UserName, employee.Password)).AccessToken;

        using var response = await EmployeesApi.SendAsync(client, new HttpMethod(method), route.Replace("{id}", target.Employee.Id.ToString(), StringComparison.Ordinal), employeeToken, BodyFor(method, route));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [MemberData(nameof(AdminRoutes))]
    public async Task EveryEmployeesRoute_Anonymous_Returns401(string method, string route)
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await EmployeesApi.SendAsync(client, new HttpMethod(method), route.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal), token: null, BodyFor(method, route));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Employee_SeesOnlyTheirOwnProfile_AndCannotReadAnotherEmployee()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var other = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        var me = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        var token = (await AuthApi.SignInAsync(client, me.UserName, me.Password)).AccessToken;

        using var profile = await AuthApi.GetAsync(client, "/api/me/profile", token);
        using var otherDetails = await AuthApi.GetAsync(client, $"/api/employees/{other.Employee.Id}", token);
        using var spoofedQuery = await AuthApi.GetAsync(client, $"/api/me/profile?employeeId={other.Employee.Id}", token);

        profile.StatusCode.Should().Be(HttpStatusCode.OK);
        var mine = (await profile.Content.ReadFromJsonAsync<MyProfile>(Json.Options))!;
        mine.EmployeeId.Should().Be(me.EmployeeId);
        mine.MaskedNationalId.Should().StartWith("••••••••");
        mine.CanUploadSignature.Should().BeTrue();
        otherDetails.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await spoofedQuery.Content.ReadFromJsonAsync<MyProfile>(Json.Options))!.EmployeeId.Should().Be(me.EmployeeId, "the ID comes from the token only");
    }

    /// <summary>A well-formed body for each route, so the response reflects authorization and not content negotiation.</summary>
    private static object? BodyFor(string method, string route) => (method, route) switch
    {
        ("POST", _) when route.EndsWith("/signature", StringComparison.Ordinal) =>
            EmployeesApi.FileForm(EmployeeManagement.Tests.Samples.TestImages.Png(), "s.png", "image/png"),
        ("POST" or "PUT" or "PATCH", _) => EmployeesApi.NewEmployee(),
        _ => null,
    };
}
