using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Infrastructure.Persistence.Seeding;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Persistence;

/// <summary>
/// The unit of work's transactions under SQL Server's retrying execution strategy: a transient failure in the middle of a
/// multi-save transaction (our save, then ASP.NET Core Identity's own saves) must be retried from a clean state, so the
/// result is stored exactly once. The fault is a <see cref="TimeoutException"/>, which the strategy treats as transient.
/// </summary>
public sealed class TransactionRetryTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task Deactivate_TransientFailureAfterTheFirstSave_IsRetriedAndStoredExactlyOnce()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        await SignInAsSeededAdminAsync();

        // Attempt 1 saves the employee (and its audit row), then Identity's UPDATE of the user fails once.
        var fault = CommandHookInterceptor.FailOnce(sql => sql.Contains("UPDATE [Users]", StringComparison.Ordinal));
        await using (var services = CreateServicesWith(fault))
        await using (var scope = services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<EmployeeService>()
                .SetStatusAsync(account.EmployeeId, isActive: false, CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
        }

        fault.MatchCount.Should().Be(2, "the failed attempt was retried once");
        await using var check = Fixture.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Employees.SingleAsync(e => e.Id == account.EmployeeId)).IsActive.Should().BeFalse("the retry must apply the update again");
        (await db.Users.SingleAsync(u => u.Id == account.UserId)).IsActive.Should().BeFalse();
        (await db.AuditLogs.CountAsync(l => l.EntityId == account.EmployeeId.ToString() && l.Action == AuditAction.Deactivated))
            .Should().Be(1, "audit rows are written once, not once per attempt");
    }

    [Fact]
    public async Task ResetPassword_TransientFailureBetweenIdentitySaves_IsRetriedAndTheNewPasswordWorks()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        await SignInAsSeededAdminAsync();

        // UserManager saves several times while resetting; the second save fails once, after the first one was accepted.
        var fault = CommandHookInterceptor.FailOnce(sql => sql.Contains("UPDATE [Users]", StringComparison.Ordinal), onMatch: 2);
        Result<ResetPasswordResponse> result;
        await using (var services = CreateServicesWith(fault))
        await using (var scope = services.CreateAsyncScope())
        {
            result = await scope.ServiceProvider.GetRequiredService<EmployeeService>()
                .ResetPasswordAsync(account.EmployeeId, CancellationToken.None);
        }

        result.IsSuccess.Should().BeTrue(result.Error?.Message);
        fault.MatchCount.Should().BeGreaterThan(2, "the failed attempt was retried");
        await using var check = Fixture.CreateScope();
        var users = check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByIdAsync(account.UserId.ToString()))!;
        (await users.CheckPasswordAsync(user, result.Value.TemporaryPassword)).Should().BeTrue();
        user.MustChangePassword.Should().BeTrue();
        (await check.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .CountAsync(l => l.EntityId == account.EmployeeId.ToString() && l.Action == AuditAction.PasswordReset)).Should().Be(1);
    }

    private ServiceProvider CreateServicesWith(CommandHookInterceptor interceptor) =>
        Fixture.CreateServices(configureServices: services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(interceptor)));

    private async Task SignInAsSeededAdminAsync()
    {
        await using var scope = Fixture.CreateScope();
        var admin = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking()
            .SingleAsync(u => u.UserName == DbInitializer.AdminUserName);
        Fixture.CurrentUser.SignInAs(admin.Id, admin.EmployeeId, "Admin");
    }
}
