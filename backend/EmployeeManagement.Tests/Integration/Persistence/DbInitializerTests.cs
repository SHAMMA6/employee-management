using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Infrastructure.Persistence.Seeding;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Persistence;

public sealed class DbInitializerTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task Seed_OnAnEmptyDatabase_CreatesRolesAndAnAdminLinkedToAProfile()
    {
        await using var scope = Fixture.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        (await db.Roles.Select(r => r.Name).ToListAsync()).Should().BeEquivalentTo(["Admin", "Employee"]);

        var admin = await users.FindByNameAsync(DbInitializer.AdminUserName);
        admin.Should().NotBeNull();
        admin!.MustChangePassword.Should().BeFalse("the fixture sets Seed:AdminMustChangePassword=false");
        admin.EmployeeId.Should().NotBeNull();
        (await users.IsInRoleAsync(admin, nameof(EmployeeRole.Admin))).Should().BeTrue();
        (await users.CheckPasswordAsync(admin, SqlServerDatabaseFixture.AdminPassword)).Should().BeTrue();
        admin.PasswordHash.Should().NotContain(SqlServerDatabaseFixture.AdminPassword);

        var profile = await db.Employees.SingleAsync(e => e.Id == admin.EmployeeId);
        profile.EmployeeNumber.Should().MatchRegex("^EMP-[0-9]{5}$");
    }

    [Fact]
    public async Task Seed_WithDemoData_CreatesTheDemoSetAndNoRecordsForToday()
    {
        await using var services = Fixture.CreateServices(new Dictionary<string, string?> { ["Seed:DemoData"] = "true" });

        await SeedAsync(services);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = scope.ServiceProvider.GetRequiredService<IBusinessClock>().Now().Date;
        var demoEmployees = await db.Employees.Where(e => e.NationalId != "ADMIN00001").ToListAsync();

        demoEmployees.Should().HaveCount(12);
        demoEmployees.Count(e => !e.IsActive).Should().Be(1);
        demoEmployees.Should().Contain(e => e.FirstName == "فاطمة");
        var withSignature = demoEmployees.Where(e => e.HasSignature).ToList();
        withSignature.Should().HaveCount(5, "some demo employees have a signature and the rest can show the upload flow");
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        foreach (var employee in withSignature)
        {
            (await storage.ReadAsync(employee.SignaturePath!, CancellationToken.None)).Should().NotBeNullOrEmpty();
        }

        var records = await db.AttendanceRecords.AsNoTracking().ToListAsync();
        records.Should().NotBeEmpty();
        records.Should().NotContain(r => r.AttendanceDate >= today);
        records.Should().Contain(r => r.Status == AttendanceStatus.Late);
        records.Should().OnlyContain(r => r.AttendanceDate.DayOfWeek != DayOfWeek.Saturday && r.AttendanceDate.DayOfWeek != DayOfWeek.Sunday);

        var userNames = await db.Users.Where(u => u.UserName != DbInitializer.AdminUserName).Select(u => u.UserName).ToListAsync();
        userNames.Should().BeEquivalentTo(demoEmployees.Select(e => e.EmployeeNumber));
    }

    [Fact]
    public async Task Seed_RunTwice_ChangesNothingTheSecondTime()
    {
        await using var services = Fixture.CreateServices(new Dictionary<string, string?> { ["Seed:DemoData"] = "true" });
        await SeedAsync(services);
        var before = await CountRowsAsync(services);

        await SeedAsync(services);

        (await CountRowsAsync(services)).Should().Be(before);
    }

    [Fact]
    public async Task Seed_WritesNoAuditRows()
    {
        await using var services = Fixture.CreateServices(new Dictionary<string, string?> { ["Seed:DemoData"] = "true" });

        await SeedAsync(services);

        await using var scope = services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ExecuteInTransaction_WhenTheWorkFails_RollsBackEverySave()
    {
        await using var scope = Fixture.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var employees = scope.ServiceProvider.GetRequiredService<IEmployeeRepository>();
        var nationalId = TestData.UniqueNationalId();

        var act = () => unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                employees.Add(TestData.NewEmployee(nationalId));
                await unitOfWork.SaveChangesAsync(token);
                throw new InvalidOperationException("second step failed");
            },
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        await using var verify = Fixture.CreateScope();
        (await verify.ServiceProvider.GetRequiredService<AppDbContext>().Employees.IgnoreQueryFilters().AnyAsync(e => e.NationalId == nationalId))
            .Should().BeFalse();
    }

    private static async Task SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DbInitializer>().SeedAsync(CancellationToken.None);
    }

    private static async Task<(int Employees, int Users, int Roles, int UserRoles, int Attendance)> CountRowsAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (
            await db.Employees.IgnoreQueryFilters().CountAsync(),
            await db.Users.CountAsync(),
            await db.Roles.CountAsync(),
            await db.UserRoles.CountAsync(),
            await db.AttendanceRecords.CountAsync());
    }
}
