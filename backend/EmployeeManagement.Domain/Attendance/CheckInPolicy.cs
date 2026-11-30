namespace EmployeeManagement.Domain.Attendance;

/// <summary>
/// The pure check-in decision, in the order of spec §4.2 (PLAN D-18): active account → time window → duplicate.
/// The database unique index <c>UX_Attendance_Employee_Date</c> is the final defense against concurrent duplicates.
/// </summary>
public static class CheckInPolicy
{
    public static CheckInDecision Evaluate(TimeOnly localTime, bool isActive, bool alreadyCheckedIn, CheckInWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (!isActive)
        {
            return CheckInDecision.Reject(CheckInOutcome.AccountInactive);
        }

        if (!window.Contains(localTime))
        {
            return CheckInDecision.Reject(CheckInOutcome.OutsideWindow);
        }

        if (alreadyCheckedIn)
        {
            return CheckInDecision.Reject(CheckInOutcome.AlreadyCheckedIn);
        }

        return CheckInDecision.Accept(window.StatusFor(localTime));
    }
}
