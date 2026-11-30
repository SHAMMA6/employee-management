using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Employees;

/// <summary>Spec §12 "Pagination and sorting return stable, consistent results" plus search and filters.</summary>
public sealed class EmployeeListTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task Paging_25EmployeesWithTheSameLastName_HasNoDuplicatesOrGapsAndIsRepeatable()
    {
        await SeedEmployeesAsync(25, lastName: "Haddad");
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);

        var firstWalk = await WalkAsync(client, admin.AccessToken, "search=Haddad&sortBy=lastName&pageSize=10");
        var secondWalk = await WalkAsync(client, admin.AccessToken, "search=Haddad&sortBy=lastName&pageSize=10");

        firstWalk.Should().HaveCount(25).And.OnlyHaveUniqueItems();
        secondWalk.Should().Equal(firstWalk, "the same query returns the same order every time");
    }

    [Fact]
    public async Task Paging_ReportsTotalsAndClampsThePageSize()
    {
        await SeedEmployeesAsync(12, lastName: "Nasser");
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);

        var page = await ListAsync(client, admin.AccessToken, "search=Nasser&page=2&pageSize=5");
        var huge = await ListAsync(client, admin.AccessToken, "pageSize=5000");

        page.TotalCount.Should().Be(12);
        page.TotalPages.Should().Be(3);
        page.Items.Should().HaveCount(5);
        huge.PageSize.Should().Be(100);
    }

    [Fact]
    public async Task Search_ByNameNumberPhoneAndExactNationalId_FindsTheEmployee()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken, EmployeesApi.NewEmployee(firstName: "Zainab", lastName: "Qasim", nationalId: "784-1999-9999999-9"));

        foreach (var term in new[] { "Zain", "Zainab Qasim", created.Employee.EmployeeNumber, "784-1999-9999999-9", "784199999999999" })
        {
            var result = await ListAsync(client, admin.AccessToken, $"search={Uri.EscapeDataString(term)}");
            result.Items.Should().ContainSingle(i => i.Id == created.Employee.Id, $"'{term}' should match");
        }

        var partialNationalId = await ListAsync(client, admin.AccessToken, "search=99999999");
        partialNationalId.Items.Should().NotContain(i => i.Id == created.Employee.Id, "National IDs match exactly, never partially");
    }

    [Fact]
    public async Task Filters_ByStatusAndRole_ReturnOnlyMatchingEmployees()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var inactive = EmployeesApi.NewEmployee(lastName: "Inactive");
        inactive["isActive"] = false;
        await EmployeesApi.CreateAsync(client, admin.AccessToken, inactive);

        var inactiveOnly = await ListAsync(client, admin.AccessToken, "status=inactive");
        var adminsOnly = await ListAsync(client, admin.AccessToken, "role=Admin");

        inactiveOnly.Items.Should().NotBeEmpty().And.OnlyContain(i => !i.IsActive);
        adminsOnly.Items.Should().NotBeEmpty().And.OnlyContain(i => i.Role == EmployeeRole.Admin);
    }

    [Fact]
    public async Task Sort_ByNonWhitelistedField_Returns400()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);

        using var response = await AuthApi.GetAsync(client, "/api/employees?sortBy=passwordHash", admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthApi.ProblemAsync(response)).GetProperty("errors").TryGetProperty("sortBy", out _).Should().BeTrue();
    }

    [Theory]
    [InlineData("employeeNumber")]
    [InlineData("firstName")]
    [InlineData("email")]
    [InlineData("phoneNumber")]
    [InlineData("dateOfBirth")]
    [InlineData("createdAtUtc")]
    [InlineData("isActive")]
    public async Task Sort_ByEachWhitelistedField_Works(string sortBy)
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);

        using var response = await AuthApi.GetAsync(client, $"/api/employees?sortBy={sortBy}&sortDirection=desc", admin.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task SeedEmployeesAsync(int count, string lastName)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        for (var i = 0; i < count; i++)
        {
            db.Employees.Add(Employee.Create("Same", lastName, "+971501234567", TestData.UniqueNationalId(), new DateOnly(1990, 1, 15)));
        }

        await db.SaveChangesAsync();
    }

    private static async Task<List<Guid>> WalkAsync(HttpClient client, string token, string query)
    {
        var ids = new List<Guid>();
        for (var page = 1; ; page++)
        {
            var result = await ListAsync(client, token, $"{query}&page={page}");
            ids.AddRange(result.Items.Select(i => i.Id));
            if (page >= result.TotalPages)
            {
                return ids;
            }
        }
    }

    private static async Task<PagedResult<EmployeeListItem>> ListAsync(HttpClient client, string token, string query)
    {
        using var response = await AuthApi.GetAsync(client, $"/api/employees?{query}", token);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PagedResult<EmployeeListItem>>(Json.Options))!;
    }
}
