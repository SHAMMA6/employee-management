namespace EmployeeManagement.Domain.Attendance;

/// <summary>Status of one employee on one day, for weekly summaries and the daily board (PLAN §7.4).</summary>
public enum DayStatus
{
    Present,
    Late,
    Absent,
    Off,
    Upcoming,
    NotCheckedIn,
}

/// <summary>Where "now" is relative to the check-in window.</summary>
public enum WindowState
{
    NotOpenYet,
    Open,
    Closed,
}

/// <summary>Pure day-status rules (PLAN §7.4), shared by the employee week view and the admin daily board.</summary>
public static class DayStatusRules
{
    /// <summary>
    /// A record → Present/Late. No record: future date → Upcoming; non-working day → Off; today while the window has not
    /// closed → NotCheckedIn; otherwise → Absent.
    /// </summary>
    public static DayStatus For(
        AttendanceStatus? recordStatus,
        DateOnly date,
        DateOnly today,
        TimeOnly nowLocal,
        IEnumerable<DayOfWeek> workingDays,
        CheckInWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (recordStatus is { } status)
        {
            return status == AttendanceStatus.Late ? DayStatus.Late : DayStatus.Present;
        }

        if (date > today)
        {
            return DayStatus.Upcoming;
        }

        if (!workingDays.Contains(date.DayOfWeek))
        {
            return DayStatus.Off;
        }

        return date == today && WindowStateAt(nowLocal, window) != WindowState.Closed
            ? DayStatus.NotCheckedIn
            : DayStatus.Absent;
    }

    public static WindowState WindowStateAt(TimeOnly nowLocal, CheckInWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var time = CheckInWindow.TruncateToSeconds(nowLocal);
        if (time < window.Start)
        {
            return WindowState.NotOpenYet;
        }

        return time <= window.End ? WindowState.Open : WindowState.Closed;
    }
}
