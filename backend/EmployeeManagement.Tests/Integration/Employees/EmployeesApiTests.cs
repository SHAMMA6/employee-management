using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Employees;

/// <summary>Spec §12 employee scenarios and PLAN §10.2/10.3 lifecycle tests through the real API.</summary>
public sealed class EmployeesApiTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task Create_ValidEmployee_Returns201AndTheNewUserMustChangeTheTemporaryPassword()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var body = EmployeesApi.NewEmployee(firstName: "محمد", lastName: "Al-Hashimi", nationalId: "784-1990-7654321-1");

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Post, "/api/employees", admin.AccessToken, body);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CreateEmployeeResponse>(Json.Options))!;
        response.Headers.Location!.ToString().Should().EndWith($"/api/employees/{created.Employee.Id}");
        created.Employee.EmployeeNumber.Should().MatchRegex("^EMP-[0-9]{5}$");
        created.Employee.UserName.Should().Be(created.Employee.EmployeeNumber);
        created.Employee.PhoneNumber.Should().Be("+971501234567", "phones are stored in E.164");
        created.Employee.NationalId.Should().Be("784199076543211", "National IDs are normalized");
        created.Employee.MaskedNationalId.Should().Be("••••••••3211");
        created.Employee.Age.Should().Be(36);
        created.TemporaryPassword.Should().HaveLength(14);

        var signedIn = await AuthApi.SignInAsync(client, created.Employee.UserName, created.TemporaryPassword);
        signedIn.Body.User.MustChangePassword.Should().BeTrue();
        using var blocked = await AuthApi.GetAsync(client, "/api/me/profile", signedIn.AccessToken);
        blocked.StatusCode.Should().Be(HttpStatusCode.Forbidden, "a temporary password must be changed first");

        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .AnyAsync(l => l.EntityId == created.Employee.Id.ToString() && l.Action == AuditAction.Created)).Should().BeTrue();
    }

    [Theory]
    [InlineData("784-1990-1111111-1")]
    [InlineData("784199011111111")]
    [InlineData(" 784 1990 1111111 1 ")]
    public async Task Create_WithExistingNationalIdInAnyFormat_Returns409OnTheField(string duplicate)
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        await EmployeesApi.CreateAsync(client, admin.AccessToken, EmployeesApi.NewEmployee(nationalId: "784-1990-1111111-1"));

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Post, "/api/employees", admin.AccessToken, EmployeesApi.NewEmployee(nationalId: duplicate));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("employee.national_id_taken");
        problem.GetProperty("errors").GetProperty("nationalId")[0].GetString().Should().Be("An employee with this National ID already exists.");
    }

    [Fact]
    public async Task Create_WithExistingEmail_Returns409OnTheEmailField()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Post, "/api/employees", admin.AccessToken, EmployeesApi.NewEmployee(email: "ADMIN@example.com"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemAsync(response)).GetProperty("errors").GetProperty("email")[0].GetString().Should().Be("This email is already in use.");
    }

    [Fact]
    public async Task Create_WithInvalidFields_Returns400WithEveryFieldError()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var body = EmployeesApi.NewEmployee(firstName: "S4ra");
        body["phoneNumber"] = "12345";
        body["dateOfBirth"] = "2015-01-01";

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Post, "/api/employees", admin.AccessToken, body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errors = (await AuthApi.ProblemAsync(response)).GetProperty("errors");
        errors.TryGetProperty("firstName", out _).Should().BeTrue();
        errors.TryGetProperty("phoneNumber", out _).Should().BeTrue();
        errors.TryGetProperty("dateOfBirth", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Update_WithCurrentRowVersion_SavesAndChangesEmailAndRole()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken);

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/employees/{created.Employee.Id}", admin.AccessToken, UpdateBody(created.Employee, role: "Admin", email: "promoted@example.com"));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = (await response.Content.ReadFromJsonAsync<EmployeeDetails>(Json.Options))!;
        updated.LastName.Should().Be("Updated");
        updated.Email.Should().Be("promoted@example.com");
        updated.Role.Should().Be(EmployeeManagement.Domain.Employees.EmployeeRole.Admin);
        updated.RowVersion.Should().NotBe(created.Employee.RowVersion);

        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .AnyAsync(l => l.EntityId == created.Employee.Id.ToString() && l.Action == AuditAction.RoleChanged)).Should().BeTrue();
    }

    [Fact]
    public async Task Update_WithStaleRowVersion_Returns409ConcurrencyConflict()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        using (var first = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/employees/{created.Employee.Id}", admin.AccessToken, UpdateBody(created.Employee)))
        {
            first.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var stale = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/employees/{created.Employee.Id}", admin.AccessToken, UpdateBody(created.Employee));

        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await AuthApi.ProblemAsync(stale);
        problem.GetProperty("code").GetString().Should().Be("employee.concurrency_conflict");
        problem.GetProperty("detail").GetString().Should().Be("This employee was changed by someone else. Reload and try again.");
    }

    [Fact]
    public async Task Delete_HidesTheEmployeeKeepsAttendanceBlocksLoginAndIsAudited()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        var employeeToken = await EmployeesApi.SignInNewEmployeeAsync(client, created);
        await AddAttendanceAsync(created.Employee.Id);

        using var delete = await EmployeesApi.SendAsync(client, HttpMethod.Delete, $"/api/employees/{created.Employee.Id}", admin.AccessToken);

        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var get = await EmployeesApi.SendAsync(client, HttpMethod.Get, $"/api/employees/{created.Employee.Id}", admin.AccessToken);
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var list = await EmployeesApi.SendAsync(client, HttpMethod.Get, $"/api/employees?search={created.Employee.EmployeeNumber}", admin.AccessToken);
        (await list.Content.ReadFromJsonAsync<EmployeeManagement.Application.Common.PagedResult<EmployeeListItem>>(Json.Options))!.TotalCount.Should().Be(0);

        using var login = await AuthApi.LoginAsync(client, created.Employee.UserName, "Employee-New-Pa55!");
        login.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Fixture.Clock.Advance(TimeSpan.FromSeconds(61));
        using var oldToken = await AuthApi.GetAsync(client, "/api/me/profile", employeeToken);
        oldToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.AttendanceRecords.CountAsync(a => a.EmployeeId == created.Employee.Id)).Should().Be(1, "attendance history is kept");
        (await db.AuditLogs.AnyAsync(l => l.EntityId == created.Employee.Id.ToString() && l.Action == AuditAction.Deleted)).Should().BeTrue();
    }

    [Fact]
    public async Task DeactivateThenActivate_TogglesLoginAccess()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        await EmployeesApi.SignInNewEmployeeAsync(client, created);

        using (var deactivate = await EmployeesApi.SendAsync(client, HttpMethod.Patch, $"/api/employees/{created.Employee.Id}/status", admin.AccessToken, new { isActive = false }))
        {
            deactivate.StatusCode.Should().Be(HttpStatusCode.OK);
            (await deactivate.Content.ReadFromJsonAsync<EmployeeDetails>(Json.Options))!.IsActive.Should().BeFalse();
        }

        using (var blocked = await AuthApi.LoginAsync(client, created.Employee.UserName, "Employee-New-Pa55!"))
        {
            (await AuthApi.ProblemAsync(blocked)).GetProperty("detail").GetString().Should().Be("Your account is inactive. Please contact the administrator.");
        }

        using (var activate = await EmployeesApi.SendAsync(client, HttpMethod.Patch, $"/api/employees/{created.Employee.Id}/status", admin.AccessToken, new { isActive = true }))
        {
            activate.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await AuthApi.SignInAsync(client, created.Employee.UserName, "Employee-New-Pa55!");
    }

    [Fact]
    public async Task Admin_CannotDeleteOrDeactivateThemself()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var ownProfile = admin.Body.User.EmployeeId!.Value;

        using var delete = await EmployeesApi.SendAsync(client, HttpMethod.Delete, $"/api/employees/{ownProfile}", admin.AccessToken);
        using var deactivate = await EmployeesApi.SendAsync(client, HttpMethod.Patch, $"/api/employees/{ownProfile}/status", admin.AccessToken, new { isActive = false });

        (await AuthApi.ProblemAsync(delete)).GetProperty("code").GetString().Should().Be("employee.cannot_modify_self");
        (await AuthApi.ProblemAsync(deactivate)).GetProperty("detail").GetString().Should().Be("You cannot delete or deactivate your own account.");
    }

    [Fact]
    public async Task LastActiveAdmin_CannotBeDemotedDeactivatedOrDeleted()
    {
        using var client = Fixture.Api.CreateApiClient();
        var seededAdmin = await AuthApi.SignInAsAdminAsync(client);
        var second = await EmployeesApi.CreateAsync(client, seededAdmin.AccessToken, EmployeesApi.NewEmployee(role: "Admin"));
        var secondToken = await EmployeesApi.SignInNewEmployeeAsync(client, second);

        // The second admin removes the seeded admin's admin rights... allowed while two admins exist.
        var seededProfile = await EmployeesApi.GetAsync(client, secondToken, seededAdmin.Body.User.EmployeeId!.Value);
        using (var demote = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/employees/{seededProfile.Id}", secondToken, UpdateBody(seededProfile, role: "Employee")))
        {
            demote.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ...but now the second admin is the last one, so demoting themself is refused.
        // (Delete/deactivate of the last admin is covered by EmployeeServiceGuardTests: through the API the self guard fires first.)
        var secondProfile = await EmployeesApi.GetAsync(client, secondToken, second.Employee.Id);
        using var demoteLast = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/employees/{secondProfile.Id}", secondToken, UpdateBody(secondProfile, role: "Employee"));

        demoteLast.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemAsync(demoteLast)).GetProperty("detail").GetString().Should().Be("At least one active administrator is required.");
    }

    [Fact]
    public async Task ResetPassword_IssuesANewTemporaryPasswordAndSignsTheUserOut()
    {
        using var client = Fixture.Api.CreateApiClient();
        var admin = await AuthApi.SignInAsAdminAsync(client);
        var created = await EmployeesApi.CreateAsync(client, admin.AccessToken);
        await EmployeesApi.SignInNewEmployeeAsync(client, created);
        var session = await AuthApi.SignInAsync(client, created.Employee.UserName, "Employee-New-Pa55!");

        using var reset = await EmployeesApi.SendAsync(client, HttpMethod.Post, $"/api/employees/{created.Employee.Id}/reset-password", admin.AccessToken);

        reset.StatusCode.Should().Be(HttpStatusCode.OK);
        var temporary = (await reset.Content.ReadFromJsonAsync<ResetPasswordResponse>())!.TemporaryPassword;
        using (var oldRefresh = await AuthApi.RefreshAsync(client, session.RefreshCookie))
        {
            oldRefresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var oldPassword = await AuthApi.LoginAsync(client, created.Employee.UserName, "Employee-New-Pa55!"))
        {
            oldPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await AuthApi.SignInAsync(client, created.Employee.UserName, temporary)).Body.User.MustChangePassword.Should().BeTrue();
        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .AnyAsync(l => l.EntityId == created.Employee.Id.ToString() && l.Action == AuditAction.PasswordReset)).Should().BeTrue();
    }

    private static Dictionary<string, object?> UpdateBody(EmployeeDetails employee, string? role = null, string? email = null) => new()
    {
        ["firstName"] = employee.FirstName,
        ["lastName"] = "Updated",
        ["email"] = email ?? employee.Email,
        ["phoneNumber"] = employee.PhoneNumber,
        ["nationalId"] = employee.NationalId,
        ["dateOfBirth"] = employee.DateOfBirth.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        ["role"] = role ?? employee.Role.ToString(),
        ["rowVersion"] = employee.RowVersion,
    };

    private async Task AddAttendanceAsync(Guid employeeId)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AttendanceRecords.Add(AttendanceRecord.CheckIn(employeeId, new DateOnly(2026, 12, 1), new DateTime(2026, 12, 1, 4, 0, 0, DateTimeKind.Utc), AttendanceStatus.Present));
        await db.SaveChangesAsync();
    }
}
