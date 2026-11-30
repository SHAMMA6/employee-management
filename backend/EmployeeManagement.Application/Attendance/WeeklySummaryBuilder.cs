using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Application.Attendance;

/// <summary>
/// Builds an employee's week (PLAN §7.4, D-01, D-05): total = Σ worked minutes of completed days (missing check-outs count
/// 0), days present, late count, missing check-outs (past days only), and one status per day.
/// </summary>
public static class WeeklySummaryBuilder
{
    public static WeeklySummary Build(
        DateOnly anyDateInWeek,
        IEnumerable<AttendanceDay> records,
        BusinessNow now,
        AttendanceOptions options,
        IBusinessClock clock)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(options);

        var weekStart = WeekCalculator.StartOfWeek(anyDateInWeek, options.WeekStartsOn);
        var weekEnd = weekStart.AddDays(6);
        var window = options.ToCheckInWindow();
        var byDate = records
            .Where(r => r.AttendanceDate >= weekStart && r.AttendanceDate <= weekEnd)
            .ToDictionary(r => r.AttendanceDate);

        var days = WeekCalculator.DaysOfWeek(weekStart, options.WeekStartsOn)
            .Select(date =>
            {
                byDate.TryGetValue(date, out var record);
                return new DaySummary(
                    date,
                    date.DayOfWeek,
                    DayStatusRules.For(record?.Status, date, now.Date, now.Time, options.WorkingDays, window),
                    record is null ? null : AttendanceViews.LocalTime(record.CheckInAtUtc, clock),
                    record?.CheckOutAtUtc is { } checkOut ? AttendanceViews.LocalTime(checkOut, clock) : null,
                    record?.WorkedMinutes,
                    record is not null && AttendanceViews.IsCheckOutMissing(record.CheckOutAtUtc, date, now.Date));
            })
            .ToList();

        var weekRecords = byDate.Values.ToList();
        return new WeeklySummary(
            weekStart,
            weekEnd,
            weekRecords.Sum(r => r.WorkedMinutes ?? 0),
            options.WeeklyTargetHours * 60,
            weekRecords.Count,
            weekRecords.Count(r => r.Status == AttendanceStatus.Late),
            weekRecords.Count(r => AttendanceViews.IsCheckOutMissing(r.CheckOutAtUtc, r.AttendanceDate, now.Date)),
            days);
    }
}
