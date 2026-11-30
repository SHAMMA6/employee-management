namespace EmployeeManagement.Domain.Attendance;

public enum CheckInOutcome
{
    Accepted,
    AccountInactive,
    OutsideWindow,
    AlreadyCheckedIn,
}

/// <summary>Result of <see cref="CheckInPolicy.Evaluate"/>. <see cref="Status"/> is set only when the check-in is accepted.</summary>
public sealed record CheckInDecision(CheckInOutcome Outcome, AttendanceStatus? Status)
{
    public bool IsAccepted => Outcome == CheckInOutcome.Accepted;

    public static CheckInDecision Accept(AttendanceStatus status) => new(CheckInOutcome.Accepted, status);

    public static CheckInDecision Reject(CheckInOutcome outcome) => new(outcome, null);
}
