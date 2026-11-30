using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Common;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Domain;

public sealed class AttendanceRecordTests
{
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly DateOnly Date = new(2026, 11, 30);
    private static readonly DateTime CheckInUtc = new(2026, 11, 30, 4, 2, 0, DateTimeKind.Utc); // 08:02 Dubai

    [Fact]
    public void CheckIn_SetsDateTimeStatusAndNoCheckOut()
    {
        var record = AttendanceRecord.CheckIn(EmployeeId, Date, CheckInUtc, AttendanceStatus.Present);

        record.EmployeeId.Should().Be(EmployeeId);
        record.AttendanceDate.Should().Be(Date);
        record.CheckInAtUtc.Should().Be(CheckInUtc);
        record.CreatedAtUtc.Should().Be(CheckInUtc);
        record.Status.Should().Be(AttendanceStatus.Present);
        record.IsCheckedOut.Should().BeFalse();
        record.WorkedMinutes.Should().BeNull();
    }

    [Fact]
    public void CheckIn_WithoutEmployee_Throws()
    {
        var act = () => AttendanceRecord.CheckIn(Guid.Empty, Date, CheckInUtc, AttendanceStatus.Present);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void CheckIn_WithNonUtcTime_Throws()
    {
        var act = () => AttendanceRecord.CheckIn(EmployeeId, Date, DateTime.SpecifyKind(CheckInUtc, DateTimeKind.Unspecified), AttendanceStatus.Present);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void CheckOut_AfterCheckIn_ComputesWholeMinutesRoundedDown()
    {
        var record = AttendanceRecord.CheckIn(EmployeeId, Date, CheckInUtc, AttendanceStatus.Present);

        record.CheckOut(CheckInUtc.AddHours(8).AddMinutes(59).AddSeconds(59));

        record.WorkedMinutes.Should().Be(539);
        record.IsCheckedOut.Should().BeTrue();
        record.UpdatedAtUtc.Should().Be(record.CheckOutAtUtc);
    }

    [Fact]
    public void CheckOut_Twice_Throws()
    {
        var record = AttendanceRecord.CheckIn(EmployeeId, Date, CheckInUtc, AttendanceStatus.Present);
        record.CheckOut(CheckInUtc.AddHours(8));

        record.Invoking(r => r.CheckOut(CheckInUtc.AddHours(9))).Should().Throw<DomainException>();
    }

    [Fact]
    public void CheckOut_NotAfterCheckIn_ThrowsAndLeavesTheRecordOpen()
    {
        var record = AttendanceRecord.CheckIn(EmployeeId, Date, CheckInUtc, AttendanceStatus.Present);

        record.Invoking(r => r.CheckOut(CheckInUtc)).Should().Throw<DomainException>();
        record.IsCheckedOut.Should().BeFalse();
    }

    [Fact]
    public void Correct_RecomputesMinutesAndRecordsWhoAndWhy()
    {
        var record = AttendanceRecord.CheckIn(EmployeeId, Date, CheckInUtc, AttendanceStatus.Present);
        var adminId = Guid.NewGuid();
        var correctedAt = CheckInUtc.AddDays(1);

        record.Correct(CheckInUtc.AddMinutes(40), CheckInUtc.AddHours(9), AttendanceStatus.Late, "  Forgot to check out  ", adminId, correctedAt);

        record.WorkedMinutes.Should().Be(500);
        record.Status.Should().Be(AttendanceStatus.Late);
        record.CorrectionReason.Should().Be("Forgot to check out");
        record.CorrectedByUserId.Should().Be(adminId);
        record.IsCorrected.Should().BeTrue();
        record.UpdatedAtUtc.Should().Be(correctedAt);
    }

    [Fact]
    public void Correct_WithTooShortReason_ThrowsAndKeepsTheOriginalValues()
    {
        var record = AttendanceRecord.CheckIn(EmployeeId, Date, CheckInUtc, AttendanceStatus.Present);

        record.Invoking(r => r.Correct(CheckInUtc, CheckInUtc.AddHours(8), AttendanceStatus.Present, "oops", Guid.NewGuid(), CheckInUtc))
            .Should().Throw<DomainException>();
        record.IsCorrected.Should().BeFalse();
        record.IsCheckedOut.Should().BeFalse();
    }
}
