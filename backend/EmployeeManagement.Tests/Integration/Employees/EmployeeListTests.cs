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

    /// <summary>
    /// Four employees P, Q, R and S whose values give a different order for every key (none the reverse of another; employee
    /// number and creation time both follow creation order), so a sort that is ignored, reversed or applied to the wrong
    /// column fails. Expected ascending orders are written as letters.
    /// </summary>
    [Theory]
    [InlineData("lastName", "PQRS")]
    [InlineData("firstName", "QSPR")]
    [InlineData("email", "RQSP")]
    [InlineData("phoneNumber", "SPQR")]
    [InlineData("dateOfBirth", "QRPS")]
    [InlineData("employeeNumber", "RSQP")]
    [InlineData("createdAtUtc", "RSQP")]
    public async Task Sort_ByEachWhitelistedField_Works(string sortBy, string ascending)
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var ids = await SeedSortableEmployeesAsync(client, admin.AccessToken);
        var expected = ascending.Select(letter => ids[letter]).ToList();

        var up = await ListAsync(client, admin.AccessToken, $"search=Zort&sortBy={sortBy}&sortDirection=asc");
        var down = await ListAsync(client, admin.AccessToken, $"search=Zort&sortBy={sortBy}&sortDirection=desc");

        up.Items.Select(i => i.Id).Should().Equal(expected, $"ascending by {sortBy}");
        down.Items.Select(i => i.Id).Should().Equal(Enumerable.Reverse(expected), $"descending by {sortBy}");
    }

    [Fact]
    public async Task Sort_ByIsActive_PutsInactiveFirstAscendingAndLastDescending()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        await SeedSortableEmployeesAsync(client, admin.AccessToken); // P and R are inactive; by last name the flags alternate

        var up = await ListAsync(client, admin.AccessToken, "search=Zort&sortBy=isActive&sortDirection=asc");
        var down = await ListAsync(client, admin.AccessToken, "search=Zort&sortBy=isActive&sortDirection=desc");

        up.Items.Select(i => i.IsActive).Should().Equal(false, false, true, true);
        down.Items.Select(i => i.IsActive).Should().Equal(true, true, false, false);
    }

    /// <summary>Creates P, Q, R, S in the order R, S, Q, P (one minute apart), which fixes employee number and creation time.</summary>
    private async Task<Dictionary<char, Guid>> SeedSortableEmployeesAsync(HttpClient client, string adminToken)
    {
        var employees = new (char Letter, string FirstName, string Email, string Phone, string DateOfBirth, bool IsActive)[]
        {
            ('R', "Dina", "a.zort@example.com", "050 123 4564", "1984-06-01", false),
            ('S', "Bilal", "c.zort@example.com", "050 123 4561", "1992-06-01", true),
            ('Q', "Adam", "b.zort@example.com", "050 123 4563", "1980-06-01", true),
            ('P', "Carla", "d.zort@example.com", "050 123 4562", "1988-06-01", false),
        };

        var ids = new Dictionary<char, Guid>();
        foreach (var employee in employees)
        {
            var body = EmployeesApi.NewEmployee(firstName: employee.FirstName, lastName: $"Zort{char.ToLowerInvariant(employee.Letter)}", email: employee.Email);
            body["phoneNumber"] = employee.Phone;
            body["dateOfBirth"] = employee.DateOfBirth;
            body["isActive"] = employee.IsActive;
            ids[employee.Letter] = (await EmployeesApi.CreateAsync(client, adminToken, body)).Employee.Id;
            Fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        return ids;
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
