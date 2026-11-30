using EmployeeManagement.Domain.Common;

namespace EmployeeManagement.Domain.Attendance;

/// <summary>
/// The business-local check-in window. Both ends are inclusive at second precision (PLAN D-02); check-ins after
/// <see cref="LateAfter"/> are <see cref="AttendanceStatus.Late"/> (PLAN D-03).
/// </summary>
public sealed record CheckInWindow
{
    public CheckInWindow(TimeOnly start, TimeOnly end, TimeOnly lateAfter)
    {
        if (start >= end)
        {
            throw new DomainException("The check-in window must start before it ends.");
        }

        if (lateAfter < start || lateAfter > end)
        {
            throw new DomainException("The late threshold must be inside the check-in window.");
        }

        Start = start;
        End = end;
        LateAfter = lateAfter;
    }

    public TimeOnly Start { get; }

    public TimeOnly End { get; }

    public TimeOnly LateAfter { get; }

    /// <summary>True when the time (truncated to whole seconds) is inside the window, both ends included.</summary>
    public bool Contains(TimeOnly localTime)
    {
        var time = TruncateToSeconds(localTime);
        return time >= Start && time <= End;
    }

    public AttendanceStatus StatusFor(TimeOnly localTime) =>
        TruncateToSeconds(localTime) > LateAfter ? AttendanceStatus.Late : AttendanceStatus.Present;

    /// <summary>09:00:00.900 becomes 09:00:00, so the end of the window behaves the same for every sub-second value.</summary>
    public static TimeOnly TruncateToSeconds(TimeOnly time) => new(time.Ticks - (time.Ticks % TimeSpan.TicksPerSecond));
}
