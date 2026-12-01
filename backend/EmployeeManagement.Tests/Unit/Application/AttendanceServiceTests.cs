using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Time;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace EmployeeManagement.Tests.Unit.Application;

/// <summary>
/// Spec §12 unit tests (PLAN §10.1) through the real service with a fake clock and mocked repositories. Messages are asserted
/// byte for byte.
/// </summary>
public sealed class AttendanceServiceTests
{
    private const string WindowMessage = "Check-in is allowed only between 7:30 AM and 9:00 AM.";
    private const string DuplicateMessage = "You have already checked in today.";
    private const string InactiveMessage = "Your account is inactive. Please contact the administrator.";
    private static readonly DateOnly Today = new(2026, 12, 2);

    private readonly Guid _employeeId = Guid.NewGuid();
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IAttendanceRepository> _attendance = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Employee _employee = Employee.Create("Sara", "Ahmed", "+971501234567", "784199012345671", new DateOnly(1990, 1, 15));

    public AttendanceServiceTests()
    {
        _currentUser.Setup(c => c.EmployeeId).Returns(_employeeId);
        _employees.Setup(r => r.GetByIdAsync(_employeeId, It.IsAny<CancellationToken>())).ReturnsAsync(_employee);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    [Fact]
    public async Task CheckIn_At072959_IsRejectedWithTheWindowMessage()
    {
        var result = await CheckInAt(7, 29, 59);

        result.Error!.Code.Should().Be("attendance.outside_window");
        result.Error.Message.Should().Be(WindowMessage);
        result.Error.Type.Should().Be(ErrorType.BusinessRule);
        _attendance.Verify(a => a.Add(It.IsAny<AttendanceRecord>()), Times.Never);
    }

    [Fact]
    public async Task CheckIn_At0730_IsAcceptedAsPresent()
    {
        var result = await CheckInAt(7, 30, 0);

        result.Value.Record.Status.Should().Be(AttendanceStatus.Present);
        result.Value.Message.Should().Be("Checked in successfully at 7:30 AM.");
        _attendance.Verify(a => a.Add(It.Is<AttendanceRecord>(r => r.AttendanceDate == Today && r.EmployeeId == _employeeId)), Times.Once);
    }

    [Fact]
    public async Task CheckIn_At083001_IsAcceptedAsLateWithTheLateSuffix()
    {
        var result = await CheckInAt(8, 30, 1);

        result.Value.Record.Status.Should().Be(AttendanceStatus.Late);
        result.Value.Message.Should().Be("Checked in successfully at 8:30 AM. You are marked late.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(900)]
    public async Task CheckIn_At0900_IsAcceptedBecauseTheEndIsInclusiveAtSecondPrecision(int milliseconds)
    {
        var result = await CheckInAt(9, 0, 0, milliseconds);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task CheckIn_At090001_IsRejectedWithTheWindowMessage()
    {
        (await CheckInAt(9, 0, 1)).Error!.Message.Should().Be(WindowMessage);
    }

    [Fact]
    public async Task CheckIn_At0915_IsRejectedWithTheWindowMessage()
    {
        (await CheckInAt(9, 15, 0)).Error!.Message.Should().Be(WindowMessage);
    }

    [Fact]
    public async Task CheckIn_WhenARecordAlreadyExists_IsRejectedAsDuplicate()
    {
        _attendance.Setup(a => a.ExistsForDateAsync(_employeeId, Today, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await CheckInAt(8, 0, 0);

        result.Error!.Code.Should().Be("attendance.already_checked_in");
        result.Error.Message.Should().Be(DuplicateMessage);
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task CheckIn_WhenTheUniqueIndexRejectsTheInsert_IsReportedAsDuplicate()
    {
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UniqueConstraintViolationException("UX_Attendance_Employee_Date"));

        var result = await CheckInAt(8, 0, 0);

        result.Error!.Message.Should().Be(DuplicateMessage);
    }

    [Fact]
    public async Task CheckIn_WhenEmployeeIsInactive_IsRejectedEvenInsideTheWindow()
    {
        _employee.Deactivate();

        var result = await CheckInAt(8, 0, 0);

        result.Error!.Code.Should().Be("account.inactive");
        result.Error.Message.Should().Be(InactiveMessage);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _attendance.Verify(a => a.ExistsForDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckIn_WhenEmployeeWasDeleted_IsRejectedAsInactive()
    {
        _employees.Setup(r => r.GetByIdAsync(_employeeId, It.IsAny<CancellationToken>())).ReturnsAsync((Employee?)null);

        (await CheckInAt(8, 0, 0)).Error!.Message.Should().Be(InactiveMessage);
    }

    [Fact]
    public async Task CheckIn_UsesOnlyTheEmployeeIdFromTheCurrentUser()
    {
        var result = await CheckInAt(8, 0, 0);

        result.Value.Record.EmployeeId.Should().Be(_employeeId);
        _attendance.Verify(a => a.Add(It.Is<AttendanceRecord>(r => r.EmployeeId == _employeeId)), Times.Once);
        _attendance.Verify(a => a.Add(It.Is<AttendanceRecord>(r => r.EmployeeId != _employeeId)), Times.Never);
        _employees.Verify(r => r.GetByIdAsync(_employeeId, It.IsAny<CancellationToken>()), Times.Once);
        _employees.Verify(r => r.GetByIdAsync(It.Is<Guid>(id => id != _employeeId), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckIn_WithoutEmployeeProfile_IsForbidden()
    {
        _currentUser.Setup(c => c.EmployeeId).Returns((Guid?)null);

        (await CheckInAt(8, 0, 0)).Error!.Code.Should().Be("employee.profile_missing");
    }

    [Fact]
    public async Task CheckOut_AfterCheckIn_ComputesMinutesAndReturnsTheMessage()
    {
        var record = AttendanceRecord.CheckIn(_employeeId, Today, new DateTime(2026, 12, 2, 4, 2, 0, DateTimeKind.Utc), AttendanceStatus.Present);
        _attendance.Setup(a => a.GetForDateAsync(_employeeId, Today, It.IsAny<CancellationToken>())).ReturnsAsync(record);
        SetLocalTime(17, 1, 0);

        var result = await CreateService().CheckOutAsync(CancellationToken.None);

        result.Value.Record.WorkedMinutes.Should().Be(539);
        result.Value.Message.Should().Be("Checked out at 5:01 PM. You worked 8h 59m today.");
    }

    [Fact]
    public async Task CheckOut_WithoutCheckIn_ReturnsNotCheckedIn()
    {
        SetLocalTime(17, 0, 0);

        (await CreateService().CheckOutAsync(CancellationToken.None)).Error!.Message.Should().Be("You have not checked in today.");
    }

    [Fact]
    public async Task CheckOut_Twice_ReturnsAlreadyCheckedOut()
    {
        var record = AttendanceRecord.CheckIn(_employeeId, Today, new DateTime(2026, 12, 2, 4, 0, 0, DateTimeKind.Utc), AttendanceStatus.Present);
        record.CheckOut(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        _attendance.Setup(a => a.GetForDateAsync(_employeeId, Today, It.IsAny<CancellationToken>())).ReturnsAsync(record);
        SetLocalTime(17, 0, 0);

        (await CreateService().CheckOutAsync(CancellationToken.None)).Error!.Message.Should().Be("You have already checked out today.");
    }

    [Fact]
    public async Task CheckOut_JustAfterBusinessMidnight_LooksForTheNewDayAndFindsNoCheckIn()
    {
        // 2026-12-02 20:01 UTC is 00:01 on 3 December in Dubai: yesterday's open record cannot be closed any more (D-06).
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 2, 20, 1, 0, TimeSpan.Zero));

        var result = await CreateService().CheckOutAsync(CancellationToken.None);

        result.Error!.Code.Should().Be("attendance.not_checked_in");
        _attendance.Verify(a => a.GetForDateAsync(_employeeId, new DateOnly(2026, 12, 3), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckOut_WhenInactive_ReturnsTheExactInactiveMessage()
    {
        _employee.Deactivate();
        SetLocalTime(17, 0, 0);

        (await CreateService().CheckOutAsync(CancellationToken.None)).Error!.Message.Should().Be(InactiveMessage);
    }

    [Theory]
    [InlineData("8.15", null, "checkInLocal")]
    [InlineData("", null, "checkInLocal")]
    [InlineData("08:15", "5pm", "checkOutLocal")]
    public async Task Correct_WithAnUnparseableTime_ReturnsAValidationErrorWithoutChangingTheRecord(string checkIn, string? checkOut, string field)
    {
        var record = AttendanceRecord.CheckIn(_employeeId, Today, new DateTime(2026, 12, 2, 4, 2, 0, DateTimeKind.Utc), AttendanceStatus.Present);
        typeof(AttendanceRecord).GetProperty(nameof(AttendanceRecord.RowVersion))!.SetValue(record, new byte[] { 1, 2, 3, 4 });
        _attendance.Setup(a => a.GetByIdAsync(record.Id, It.IsAny<CancellationToken>())).ReturnsAsync(record);
        SetLocalTime(17, 0, 0);
        var request = new CorrectAttendanceRequest(checkIn, checkOut, "Badge reader was offline", Convert.ToBase64String(record.RowVersion));

        var result = await CreateService().CorrectAsync(record.Id, request, CancellationToken.None);

        result.Error!.Type.Should().Be(ErrorType.Validation);
        result.Error.FieldErrors.Should().ContainKey(field);
        record.CheckInAtUtc.Should().Be(new DateTime(2026, 12, 2, 4, 2, 0, DateTimeKind.Utc));
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private Task<Result<AttendanceActionResponse>> CheckInAt(int hour, int minute, int second, int millisecond = 0)
    {
        SetLocalTime(hour, minute, second, millisecond);
        return CreateService().CheckInAsync(CancellationToken.None);
    }

    /// <summary>Dubai is UTC+4 with no daylight saving.</summary>
    private void SetLocalTime(int hour, int minute, int second, int millisecond = 0) =>
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 2, hour, minute, second, millisecond, TimeSpan.FromHours(4)));

    private AttendanceService CreateService()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AttendanceOptions
        {
            WorkingDays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
        });
        return new AttendanceService(
            _employees.Object,
            _attendance.Object,
            _unitOfWork.Object,
            _currentUser.Object,
            new BusinessClock(_time, options),
            Mock.Of<IAuditScope>(),
            options);
    }
}
