using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Employees;

public sealed class EmployeePersistenceTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task SaveEmployee_WhenAdded_GetsSequenceNumberAndCreatedStamps()
    {
        var adminId = Guid.NewGuid();
        Fixture.CurrentUser.SignInAs(adminId);
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = TestData.NewEmployee(TestData.UniqueNationalId());
        var second = TestData.NewEmployee(TestData.UniqueNationalId());

        db.Employees.AddRange(first, second);
        await db.SaveChangesAsync();

        first.EmployeeNumber.Should().MatchRegex("^EMP-[0-9]{5}$");
        second.EmployeeNumber.Should().MatchRegex("^EMP-[0-9]{5}$");
        string.CompareOrdinal(second.EmployeeNumber, first.EmployeeNumber).Should().NotBe(0);
        first.CreatedByUserId.Should().Be(adminId);
        first.CreatedAtUtc.Should().Be(Fixture.Clock.GetUtcNow().UtcDateTime);
        first.RowVersion.Should().NotBeEmpty();
    }

    [Fact]
    public async Task SaveEmployee_WithDuplicateNationalId_ThrowsUniqueViolationWithoutTheRawValue()
    {
        await AddEmployeeAsync(TestData.NewEmployee(TestData.NationalId));

        // Same ID written differently: normalization makes it identical (PLAN D-13).
        var act = () => AddEmployeeAsync(TestData.NewEmployee("784 1990 1234567 1"));

        var exception = (await act.Should().ThrowAsync<UniqueConstraintViolationException>()).Which;
        exception.ConstraintName.Should().Be("UX_Employees_NationalId");
        exception.ToString().Should().NotContain(TestData.NormalizedNationalId);
    }

    [Fact]
    public async Task SoftDeletedEmployee_IsHiddenByTheQueryFilter_ButItsNationalIdStaysReserved()
    {
        var employee = TestData.NewEmployee();
        await AddEmployeeAsync(employee);

        await using (var scope = Fixture.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IEmployeeRepository>();
            var tracked = await repository.GetByIdAsync(employee.Id, CancellationToken.None);
            tracked!.SoftDelete(Guid.NewGuid(), Fixture.Clock.GetUtcNow().UtcDateTime);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        }

        await using var verify = Fixture.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        var employees = verify.ServiceProvider.GetRequiredService<IEmployeeRepository>();

        (await employees.GetByIdAsync(employee.Id, CancellationToken.None)).Should().BeNull();
        (await db.Employees.AnyAsync(e => e.Id == employee.Id)).Should().BeFalse();
        (await db.Employees.IgnoreQueryFilters().SingleAsync(e => e.Id == employee.Id)).IsDeleted.Should().BeTrue();
        (await employees.NationalIdExistsAsync(TestData.NormalizedNationalId, null, CancellationToken.None)).Should().BeTrue();
    }

    [Fact]
    public async Task NationalIdExists_ForTheSameEmployee_IsFalse()
    {
        var employee = TestData.NewEmployee();
        await AddEmployeeAsync(employee);

        await using var scope = Fixture.CreateScope();
        var employees = scope.ServiceProvider.GetRequiredService<IEmployeeRepository>();

        (await employees.NationalIdExistsAsync(TestData.NormalizedNationalId, employee.Id, CancellationToken.None)).Should().BeFalse();
    }

    [Fact]
    public async Task UpdateEmployee_WithStaleRowVersion_ThrowsConcurrencyException()
    {
        var employee = TestData.NewEmployee();
        await AddEmployeeAsync(employee);

        await using var firstScope = Fixture.CreateScope();
        await using var secondScope = Fixture.CreateScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = await firstDb.Employees.SingleAsync(e => e.Id == employee.Id);
        var second = await secondDb.Employees.SingleAsync(e => e.Id == employee.Id);

        first.Deactivate();
        await firstDb.SaveChangesAsync();
        second.UpdateDetails("Mona", "Ahmed", "+971501234567", TestData.NationalId, new DateOnly(1990, 1, 15));

        // EF itself throws DbUpdateConcurrencyException; the unit of work (the path services use) translates it,
        // so the Application layer stays free of EF types.
        await secondDb.Invoking(db => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
        var unitOfWork = secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.Invoking(u => u.SaveChangesAsync(CancellationToken.None)).Should().ThrowAsync<ConcurrencyConflictException>();
    }

    [Fact]
    public async Task UpdateEmployee_StampsUpdatedFieldsAndReadsTimestampsBackAsUtc()
    {
        var employee = TestData.NewEmployee();
        await AddEmployeeAsync(employee);
        var editorId = Guid.NewGuid();
        Fixture.CurrentUser.SignInAs(editorId);
        Fixture.Clock.Advance(TimeSpan.FromHours(2));

        await using (var scope = Fixture.CreateScope())
        {
            var tracked = await scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().GetByIdAsync(employee.Id, CancellationToken.None);
            tracked!.UpdateDetails("Sara", "Ahmed", "+971559998877", TestData.NationalId, new DateOnly(1990, 1, 15));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        }

        await using var verify = Fixture.CreateScope();
        var saved = await verify.ServiceProvider.GetRequiredService<AppDbContext>().Employees.AsNoTracking().SingleAsync(e => e.Id == employee.Id);
        saved.UpdatedByUserId.Should().Be(editorId);
        saved.UpdatedAtUtc.Should().Be(Fixture.Clock.GetUtcNow().UtcDateTime);
        saved.UpdatedAtUtc!.Value.Kind.Should().Be(DateTimeKind.Utc);
        saved.CreatedAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    private async Task AddEmployeeAsync(EmployeeManagement.Domain.Employees.Employee employee)
    {
        await using var scope = Fixture.CreateScope();
        scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().Add(employee);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
    }
}
