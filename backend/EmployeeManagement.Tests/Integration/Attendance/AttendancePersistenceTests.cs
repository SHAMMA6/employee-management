using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Attendance;

public sealed class AttendancePersistenceTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static readonly DateOnly Today = new(2026, 12, 2);
    private static readonly DateTime CheckInUtc = new(2026, 12, 2, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task SaveAttendance_SameEmployeeSameDate_IsRejectedByTheSpecIndex()
    {
        var employeeId = await AddEmployeeAsync();
        await AddCheckInAsync(employeeId);

        var act = () => AddCheckInAsync(employeeId);

        (await act.Should().ThrowAsync<UniqueConstraintViolationException>())
            .Which.ConstraintName.Should().Be("UX_Attendance_Employee_Date");
    }

    [Fact]
    public async Task ConcurrentCheckIns_SameEmployeeSameDate_StoreExactlyOneRow()
    {
        var employeeId = await AddEmployeeAsync();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            try
            {
                await AddCheckInAsync(employeeId);
                return "saved";
            }
            catch (UniqueConstraintViolationException exception) when (exception.ConstraintName == "UX_Attendance_Employee_Date")
            {
                return "duplicate";
            }
        }));

        attempts.Count(a => a == "saved").Should().Be(1);
        attempts.Count(a => a == "duplicate").Should().Be(19);
        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AttendanceRecords.CountAsync(a => a.EmployeeId == employeeId))
            .Should().Be(1);
    }

    [Fact]
    public async Task CheckOut_PersistsWorkedMinutesAndUtcTimestamps()
    {
        var employeeId = await AddEmployeeAsync();
        await AddCheckInAsync(employeeId);

        await using (var scope = Fixture.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IAttendanceRepository>();
            var record = await repository.GetForDateAsync(employeeId, Today, CancellationToken.None);
            record!.CheckOut(CheckInUtc.AddHours(9).AddMinutes(4));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        }

        await using var verify = Fixture.CreateScope();
        var saved = await verify.ServiceProvider.GetRequiredService<AppDbContext>().AttendanceRecords.AsNoTracking()
            .SingleAsync(a => a.EmployeeId == employeeId);
        saved.WorkedMinutes.Should().Be(544);
        saved.Status.Should().Be(AttendanceStatus.Present);
        saved.CheckOutAtUtc!.Value.Kind.Should().Be(DateTimeKind.Utc);
        (await verify.ServiceProvider.GetRequiredService<IAttendanceRepository>().ExistsForDateAsync(employeeId, Today, CancellationToken.None))
            .Should().BeTrue();
    }

    private async Task<Guid> AddEmployeeAsync()
    {
        await using var scope = Fixture.CreateScope();
        var employee = TestData.NewEmployee(TestData.UniqueNationalId());
        scope.ServiceProvider.GetRequiredService<IEmployeeRepository>().Add(employee);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        return employee.Id;
    }

    private async Task AddCheckInAsync(Guid employeeId)
    {
        await using var scope = Fixture.CreateScope();
        scope.ServiceProvider.GetRequiredService<IAttendanceRepository>()
            .Add(AttendanceRecord.CheckIn(employeeId, Today, CheckInUtc, AttendanceStatus.Present));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
    }
}
