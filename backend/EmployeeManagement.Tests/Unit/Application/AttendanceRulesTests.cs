using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Audit;
using EmployeeManagement.Application.Dashboard;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Infrastructure.Persistence.Queries;
using EmployeeManagement.Infrastructure.Time;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace EmployeeManagement.Tests.Unit.Application;

/// <summary>Weekly minutes, day statuses, dashboard arithmetic and audit diffs (PLAN §7.4, §7.5, §10.1).</summary>
public sealed class AttendanceRulesTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 2);
    private static readonly DayOfWeek[] WorkingDays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    private static readonly CheckInWindow Window = new(new TimeOnly(7, 30), new TimeOnly(9, 0), new TimeOnly(8, 30));

    [Fact]
    public void WeeklySummary_MondayStart_SumsCompletedDaysAndExcludesMissingCheckOuts()
    {
        var records = new[]
        {
            Day(new DateOnly(2026, 11, 29), 480, AttendanceStatus.Present), // Sunday: previous Monday-week
            Day(new DateOnly(2026, 11, 30), 480, AttendanceStatus.Present), // Monday
            Day(new DateOnly(2026, 12, 1), null, AttendanceStatus.Late),     // Tuesday, missing check-out
            Day(new DateOnly(2026, 12, 2), 510, AttendanceStatus.Present),  // today
            Day(new DateOnly(2026, 12, 7), 999, AttendanceStatus.Present),  // next Monday: outside the week
        };

        var summary = Build(records, DayOfWeek.Monday, new TimeOnly(18, 0));

        summary.WeekStart.Should().Be(new DateOnly(2026, 11, 30));
        summary.WeekEnd.Should().Be(new DateOnly(2026, 12, 6));
        summary.TotalWorkedMinutes.Should().Be(990);
        summary.DaysPresent.Should().Be(3);
        summary.LateCount.Should().Be(1);
        summary.MissingCheckOutCount.Should().Be(1);
        summary.TargetMinutes.Should().Be(2400);
        summary.Days.Select(d => d.Status).Should().Equal(
            DayStatus.Present, DayStatus.Late, DayStatus.Present, DayStatus.Upcoming, DayStatus.Upcoming, DayStatus.Upcoming, DayStatus.Upcoming);
    }

    [Fact]
    public void WeeklySummary_SundayStart_IncludesTheSundayRecord()
    {
        var records = new[]
        {
            Day(new DateOnly(2026, 11, 29), 480, AttendanceStatus.Present), // Sunday = first day of this week
            Day(new DateOnly(2026, 11, 30), 420, AttendanceStatus.Present),
        };

        var summary = Build(records, DayOfWeek.Sunday, new TimeOnly(18, 0));

        summary.WeekStart.Should().Be(new DateOnly(2026, 11, 29));
        summary.TotalWorkedMinutes.Should().Be(900);
        summary.Days[0].Status.Should().Be(DayStatus.Present);
    }

    [Theory]
    [InlineData("2026-12-01", 18, DayStatus.Absent)]       // past working day
    [InlineData("2026-12-05", 18, DayStatus.Upcoming)]     // future (even a weekend)
    [InlineData("2026-11-29", 18, DayStatus.Off)]          // past Sunday
    [InlineData("2026-12-02", 8, DayStatus.NotCheckedIn)]  // today, window open
    [InlineData("2026-12-02", 7, DayStatus.NotCheckedIn)]  // today, window not open yet
    [InlineData("2026-12-02", 10, DayStatus.Absent)]       // today, window closed
    public void DayStatus_WithoutRecord_FollowsThePlanOrder(string date, int hour, DayStatus expected)
    {
        var status = DayStatusRules.For(null, DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), Wednesday, new TimeOnly(hour, 0), WorkingDays, Window);

        status.Should().Be(expected);
    }

    [Fact]
    public void Dashboard_OnAKnownFixture_MatchesTheDefinitions()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var records = new List<DashboardRecord>
        {
            new(a, new DateOnly(2026, 11, 30), AttendanceStatus.Present, 480, true),
            new(a, new DateOnly(2026, 12, 1), AttendanceStatus.Late, 450, true),
            new(a, Wednesday, AttendanceStatus.Present, null, false),
            new(b, Wednesday, AttendanceStatus.Late, null, false),
            new(b, new DateOnly(2026, 11, 26), AttendanceStatus.Present, null, false), // last week, missing check-out
        };

        var summary = DashboardCalculator.Build(Wednesday, DayOfWeek.Monday, totalActiveEmployees: 4, records);

        summary.CheckedInToday.Should().Be(2);
        summary.NotCheckedInToday.Should().Be(2);
        summary.LateArrivalsToday.Should().Be(1);
        summary.AttendanceRecordsThisWeek.Should().Be(4);
        summary.AverageWeeklyWorkedHours.Should().Be(7.8m, "930 completed minutes ÷ 2 employees with records = 7.75 h");
        summary.MissingCheckOutsLast7Days.Should().Be(1, "today's open record is not missing yet");
        summary.Trend.Should().HaveCount(6);
        summary.Trend[^1].Should().Be(new DashboardTrendPoint(new DateOnly(2026, 11, 30), 4, 2, 15.5m));
        summary.Trend[^2].Should().Be(new DashboardTrendPoint(new DateOnly(2026, 11, 23), 1, 0, 0m));
    }

    [Fact]
    public void Dashboard_WithNoRecords_AveragesToZero()
    {
        DashboardCalculator.Build(Wednesday, DayOfWeek.Monday, 3, []).AverageWeeklyWorkedHours.Should().Be(0m);
    }

    [Fact]
    public void AuditChanges_ParsesOldAndNewIntoFieldRows()
    {
        var changes = AuditChanges.Parse("""{"LastName":"Old","NationalId":"••••••••1234"}""", """{"LastName":"New","WorkedMinutes":480}""");

        changes.Should().BeEquivalentTo(
        [
            new AuditChange("LastName", "Old", "New"),
            new AuditChange("NationalId", "••••••••1234", null),
            new AuditChange("WorkedMinutes", null, "480"),
        ]);
    }

    [Theory]
    [InlineData(539, "8h 59m")]
    [InlineData(0, "0h 0m")]
    [InlineData(61, "1h 1m")]
    public void Messages_FormatDurations(int minutes, string expected)
    {
        AttendanceMessages.Duration(minutes).Should().Be(expected);
    }

    [Fact]
    public void Messages_OutsideWindow_IsBuiltFromTheConfiguredWindow()
    {
        AttendanceErrors.OutsideWindow(new AttendanceOptions()).Message.Should().Be("Check-in is allowed only between 7:30 AM and 9:00 AM.");
        AttendanceErrors.OutsideWindow(new AttendanceOptions { CheckInWindowStart = new TimeOnly(8, 0), CheckInWindowEnd = new TimeOnly(10, 15) })
            .Message.Should().Be("Check-in is allowed only between 8:00 AM and 10:15 AM.");
    }

    [Fact]
    public void HistorySort_EveryWhitelistedKey_HasAnOrderingExpression()
    {
        var rows = new[] { new AttendanceRow { Id = Guid.NewGuid() }, new AttendanceRow { Id = Guid.NewGuid() } }.AsQueryable();

        foreach (var key in AttendanceSort.Fields)
        {
            var act = () => AttendanceQueries.ApplySort(rows, key, descending: true).ToList();
            act.Should().NotThrow($"'{key}' is whitelisted");
        }

        AttendanceSort.IsAllowed("checkInAtUtc; DROP TABLE x").Should().BeFalse();
    }

    private static WeeklySummary Build(IEnumerable<AttendanceDay> records, DayOfWeek weekStartsOn, TimeOnly nowLocal)
    {
        var options = new AttendanceOptions { WeekStartsOn = weekStartsOn, WorkingDays = [.. WorkingDays] };
        var time = new FakeTimeProvider(new DateTimeOffset(Wednesday.ToDateTime(nowLocal), TimeSpan.FromHours(4)));
        IBusinessClock clock = new BusinessClock(time, Microsoft.Extensions.Options.Options.Create(options));
        return WeeklySummaryBuilder.Build(Wednesday, records.ToList(), clock.Now(), options, clock);
    }

    private static AttendanceDay Day(DateOnly date, int? minutes, AttendanceStatus status)
    {
        var checkIn = new DateTime(date, new TimeOnly(4, 0), DateTimeKind.Utc);
        return new AttendanceDay(Guid.NewGuid(), Guid.Empty, "EMP-00002", "Sara Ahmed", date, checkIn, minutes is { } m ? checkIn.AddMinutes(m) : null, minutes, status, false, [1]);
    }
}
