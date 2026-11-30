using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Audit;

/// <summary>Spec §9 / PLAN S11: sensitive actions are audited, with National IDs masked.</summary>
public sealed class AuditTrailTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static readonly Guid AdminId = Guid.NewGuid();

    [Fact]
    public async Task CreateEmployee_WritesCreatedRowWithMaskedNationalIdUserAndIp()
    {
        Fixture.CurrentUser.SignInAs(AdminId);
        var employee = await AddEmployeeAsync();

        var log = (await AuditRowsForAsync(employee.Id)).Should().ContainSingle().Subject;
        log.Action.Should().Be(AuditAction.Created);
        log.EntityName.Should().Be(nameof(Employee));
        log.UserId.Should().Be(AdminId);
        log.IpAddress.Should().Be("203.0.113.10");
        log.OldValues.Should().BeNull();
        log.NewValues.Should().Contain("••••••••5671").And.Contain("محمد");
        log.NewValues.Should().NotContain(TestData.NormalizedNationalId);
    }

    [Fact]
    public async Task UpdateEmployee_RecordsOnlyChangedFieldsWithMaskedOldAndNewNationalIds()
    {
        var employee = await AddEmployeeAsync();
        Fixture.CurrentUser.SignInAs(AdminId);

        await ChangeAsync(employee.Id, e => e.UpdateDetails("محمد", "Saleh", e.PhoneNumber, "ZX998877", e.DateOfBirth));

        var log = (await AuditRowsForAsync(employee.Id)).Should().ContainSingle(l => l.Action == AuditAction.Updated).Subject;
        log.OldValues.Should().Contain("Al-Hashimi").And.Contain("••••••••5671").And.NotContain("PhoneNumber");
        log.NewValues.Should().Contain("Saleh").And.Contain("••••••••8877").And.NotContain("ZX998877");
    }

    [Fact]
    public async Task DeactivateEmployee_IsRecordedAsDeactivated()
    {
        var employee = await AddEmployeeAsync();

        await ChangeAsync(employee.Id, e => e.Deactivate());

        (await AuditRowsForAsync(employee.Id)).Should().Contain(l => l.Action == AuditAction.Deactivated);
    }

    [Fact]
    public async Task SoftDeleteEmployee_IsRecordedAsDeleted()
    {
        var employee = await AddEmployeeAsync();

        await ChangeAsync(employee.Id, e => e.SoftDelete(AdminId, Fixture.Clock.GetUtcNow().UtcDateTime));

        (await AuditRowsForAsync(employee.Id)).Should().Contain(l => l.Action == AuditAction.Deleted);
    }

    [Fact]
    public async Task RemoveSignature_IsRecordedAsSignatureRemoved()
    {
        var employee = await AddEmployeeAsync();
        await ChangeAsync(employee.Id, e => e.SetSignature("0123456789abcdef0123456789abcdef.png"));

        await ChangeAsync(employee.Id, e => e.RemoveSignature());

        var actions = (await AuditRowsForAsync(employee.Id)).Select(l => l.Action);
        actions.Should().Contain([AuditAction.SignatureChanged, AuditAction.SignatureRemoved]);
    }

    [Fact]
    public async Task ExplicitEntryAndOverride_AreWrittenInTheSameSave()
    {
        var employee = await AddEmployeeAsync();
        Fixture.CurrentUser.SignInAs(AdminId);

        await using (var scope = Fixture.CreateScope())
        {
            var audit = scope.ServiceProvider.GetRequiredService<IAuditScope>();
            var tracked = await scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().GetByIdAsync(employee.Id, CancellationToken.None);
            audit.Record(AuditAction.PasswordReset, "User", employee.Id.ToString(), newValues: new Dictionary<string, object?> { ["MustChangePassword"] = true });
            using (audit.OverrideAction(AuditAction.RoleChanged))
            {
                tracked!.UpdateDetails("محمد", "Al-Hashimi", "+971551112233", TestData.NationalId, tracked.DateOfBirth);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
            }
        }

        var actions = (await AuditRowsForAsync(employee.Id)).Select(l => l.Action).ToList();
        actions.Should().Contain([AuditAction.PasswordReset, AuditAction.RoleChanged]);
    }

    [Fact]
    public async Task SuppressedScope_WritesNoAuditRows()
    {
        await using var scope = Fixture.CreateScope();
        var employee = TestData.NewEmployee();
        using (scope.ServiceProvider.GetRequiredService<IAuditScope>().Suppress())
        {
            scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().Add(employee);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        }

        (await AuditRowsForAsync(employee.Id)).Should().BeEmpty();
    }

    private async Task<Employee> AddEmployeeAsync()
    {
        await using var scope = Fixture.CreateScope();
        var employee = Employee.Create("محمد", "Al-Hashimi", "+971501234567", TestData.NationalId, new DateOnly(1990, 1, 15));
        scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().Add(employee);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        return employee;
    }

    private async Task ChangeAsync(Guid employeeId, Action<Employee> change)
    {
        await using var scope = Fixture.CreateScope();
        var tracked = await scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().GetByIdAsync(employeeId, CancellationToken.None);
        change(tracked!);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
    }

    private async Task<List<AuditLog>> AuditRowsForAsync(Guid entityId)
    {
        await using var scope = Fixture.CreateScope();
        var id = entityId.ToString();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs.AsNoTracking()
            .Where(l => l.EntityId == id)
            .OrderBy(l => l.Id)
            .ToListAsync();
    }
}
