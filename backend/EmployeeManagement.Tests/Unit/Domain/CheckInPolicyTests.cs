using EmployeeManagement.Domain.Attendance;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Domain;

/// <summary>Spec §12 check-in boundaries (PLAN §10.1, D-02, D-03, D-18). Window 07:30–09:00 inclusive, late after 08:30.</summary>
public sealed class CheckInPolicyTests
{
    private static readonly CheckInWindow Window = new(new TimeOnly(7, 30), new TimeOnly(9, 0), new TimeOnly(8, 30));

    [Fact]
    public void CheckIn_At072959_IsRejectedOutsideWindow()
    {
        var decision = Evaluate(new TimeOnly(7, 29, 59));

        decision.Outcome.Should().Be(CheckInOutcome.OutsideWindow);
        decision.Status.Should().BeNull();
    }

    [Fact]
    public void CheckIn_At0730_IsAcceptedAsPresent()
    {
        var decision = Evaluate(new TimeOnly(7, 30));

        decision.IsAccepted.Should().BeTrue();
        decision.Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void CheckIn_At0830_IsAcceptedAsPresent()
    {
        Evaluate(new TimeOnly(8, 30)).Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void CheckIn_At083001_IsAcceptedAsLate()
    {
        var decision = Evaluate(new TimeOnly(8, 30, 1));

        decision.IsAccepted.Should().BeTrue();
        decision.Status.Should().Be(AttendanceStatus.Late);
    }

    [Fact]
    public void CheckIn_At0900_IsAcceptedBecauseTheWindowEndIsInclusive()
    {
        var decision = Evaluate(new TimeOnly(9, 0));

        decision.IsAccepted.Should().BeTrue();
        decision.Status.Should().Be(AttendanceStatus.Late);
    }

    [Fact]
    public void CheckIn_At0900Point900_IsAcceptedAtSecondPrecision()
    {
        Evaluate(new TimeOnly(9, 0, 0, 900)).IsAccepted.Should().BeTrue();
    }

    [Fact]
    public void CheckIn_At090001_IsRejectedOutsideWindow()
    {
        Evaluate(new TimeOnly(9, 0, 1)).Outcome.Should().Be(CheckInOutcome.OutsideWindow);
    }

    [Fact]
    public void CheckIn_At0915_IsRejectedOutsideWindow()
    {
        Evaluate(new TimeOnly(9, 15)).Outcome.Should().Be(CheckInOutcome.OutsideWindow);
    }

    [Fact]
    public void CheckIn_WhenAlreadyCheckedIn_IsRejectedAsDuplicate()
    {
        Evaluate(new TimeOnly(8, 0), alreadyCheckedIn: true).Outcome.Should().Be(CheckInOutcome.AlreadyCheckedIn);
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(9, 15)]
    public void CheckIn_WhenAccountInactive_IsRejectedBeforeAnyOtherRule(int hour, int minute)
    {
        var decision = Evaluate(new TimeOnly(hour, minute), isActive: false, alreadyCheckedIn: true);

        decision.Outcome.Should().Be(CheckInOutcome.AccountInactive);
    }

    [Fact]
    public void CheckIn_WhenAlreadyCheckedInAndOutsideWindow_ReportsTheWindowFirst()
    {
        Evaluate(new TimeOnly(9, 15), alreadyCheckedIn: true).Outcome.Should().Be(CheckInOutcome.OutsideWindow);
    }

    [Fact]
    public void Window_WhenStartIsNotBeforeEnd_IsRejected()
    {
        var create = () => new CheckInWindow(new TimeOnly(9, 0), new TimeOnly(7, 30), new TimeOnly(8, 0));

        create.Should().Throw<EmployeeManagement.Domain.Common.DomainException>();
    }

    [Fact]
    public void Window_WhenLateThresholdIsOutsideTheWindow_IsRejected()
    {
        var create = () => new CheckInWindow(new TimeOnly(7, 30), new TimeOnly(9, 0), new TimeOnly(9, 30));

        create.Should().Throw<EmployeeManagement.Domain.Common.DomainException>();
    }

    private static CheckInDecision Evaluate(TimeOnly time, bool isActive = true, bool alreadyCheckedIn = false) =>
        CheckInPolicy.Evaluate(time, isActive, alreadyCheckedIn, Window);
}
