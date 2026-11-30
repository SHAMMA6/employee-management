using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Application.Dashboard;

/// <summary>One week of the 6-week trend.</summary>
/// <param name="WeekStart">First day of the week.</param>
/// <param name="AttendanceCount">Check-ins that week.</param>
/// <param name="LateCount">Late check-ins that week.</param>
/// <param name="TotalWorkedHours">Completed hours that week (1 decimal).</param>
public sealed record DashboardTrendPoint(DateOnly WeekStart, int AttendanceCount, int LateCount, decimal TotalWorkedHours);

/// <summary>Admin dashboard (PLAN §7.5). Counts cover active employees only.</summary>
/// <param name="BusinessDate">Today (business time zone).</param>
/// <param name="WeekStart">Start of the current week.</param>
/// <param name="TotalActiveEmployees">Active employees.</param>
/// <param name="CheckedInToday">Active employees with a check-in today.</param>
/// <param name="NotCheckedInToday">Active employees without a check-in today.</param>
/// <param name="LateArrivalsToday">Late check-ins today.</param>
/// <param name="AttendanceRecordsThisWeek">Check-ins this week up to today.</param>
/// <param name="AverageWeeklyWorkedHours">
/// D-17: completed minutes this week ÷ active employees with at least one record this week, in hours (1 decimal).
/// </param>
/// <param name="MissingCheckOutsLast7Days">Past 7 days' records without a check-out.</param>
/// <param name="Trend">The last 6 weeks, oldest first.</param>
public sealed record DashboardSummary(
    DateOnly BusinessDate,
    DateOnly WeekStart,
    int TotalActiveEmployees,
    int CheckedInToday,
    int NotCheckedInToday,
    int LateArrivalsToday,
    int AttendanceRecordsThisWeek,
    decimal AverageWeeklyWorkedHours,
    int MissingCheckOutsLast7Days,
    IReadOnlyList<DashboardTrendPoint> Trend);

/// <summary>The minimum per-record data the dashboard needs.</summary>
public sealed record DashboardRecord(Guid EmployeeId, DateOnly Date, AttendanceStatus Status, int? WorkedMinutes, bool HasCheckOut);

/// <summary>Pure dashboard arithmetic (PLAN §7.5, D-17), so the numbers are unit-testable on a known fixture.</summary>
public static class DashboardCalculator
{
    public const int TrendWeeks = 6;

    public static DateOnly FirstDateNeeded(DateOnly today, DayOfWeek weekStartsOn)
    {
        var trendStart = WeekCalculator.StartOfWeek(today, weekStartsOn).AddDays(-7 * (TrendWeeks - 1));
        var sevenDaysAgo = today.AddDays(-7);
        return trendStart < sevenDaysAgo ? trendStart : sevenDaysAgo;
    }

    public static DashboardSummary Build(DateOnly today, DayOfWeek weekStartsOn, int totalActiveEmployees, IReadOnlyCollection<DashboardRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var weekStart = WeekCalculator.StartOfWeek(today, weekStartsOn);

        var todays = records.Where(r => r.Date == today).ToList();
        var thisWeek = records.Where(r => r.Date >= weekStart && r.Date <= today).ToList();
        var employeesThisWeek = thisWeek.Select(r => r.EmployeeId).Distinct().Count();
        var completedMinutesThisWeek = thisWeek.Sum(r => r.WorkedMinutes ?? 0);
        var averageHours = employeesThisWeek == 0
            ? 0m
            : Math.Round(completedMinutesThisWeek / 60m / employeesThisWeek, 1, MidpointRounding.AwayFromZero);

        var trend = Enumerable.Range(0, TrendWeeks)
            .Select(i => weekStart.AddDays(-7 * (TrendWeeks - 1 - i)))
            .Select(start =>
            {
                var week = records.Where(r => r.Date >= start && r.Date <= start.AddDays(6)).ToList();
                return new DashboardTrendPoint(
                    start,
                    week.Count,
                    week.Count(r => r.Status == AttendanceStatus.Late),
                    Math.Round(week.Sum(r => r.WorkedMinutes ?? 0) / 60m, 1, MidpointRounding.AwayFromZero));
            })
            .ToList();

        return new DashboardSummary(
            today,
            weekStart,
            totalActiveEmployees,
            todays.Count,
            Math.Max(0, totalActiveEmployees - todays.Count),
            todays.Count(r => r.Status == AttendanceStatus.Late),
            thisWeek.Count,
            averageHours,
            records.Count(r => !r.HasCheckOut && r.Date >= today.AddDays(-7) && r.Date < today),
            trend);
    }
}
