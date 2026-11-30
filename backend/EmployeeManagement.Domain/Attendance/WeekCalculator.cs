namespace EmployeeManagement.Domain.Attendance;

/// <summary>Week boundaries for weekly summaries (PLAN D-05, §7.4).</summary>
public static class WeekCalculator
{
    public static DateOnly StartOfWeek(DateOnly date, DayOfWeek weekStartsOn)
    {
        var daysSinceStart = ((int)date.DayOfWeek - (int)weekStartsOn + 7) % 7;
        return date.AddDays(-daysSinceStart);
    }

    public static DateOnly EndOfWeek(DateOnly date, DayOfWeek weekStartsOn) => StartOfWeek(date, weekStartsOn).AddDays(6);

    /// <summary>The seven dates of the week that contains <paramref name="date"/>, in order.</summary>
    public static IReadOnlyList<DateOnly> DaysOfWeek(DateOnly date, DayOfWeek weekStartsOn)
    {
        var start = StartOfWeek(date, weekStartsOn);
        return Enumerable.Range(0, 7).Select(start.AddDays).ToArray();
    }
}
