using EmployeeManagement.Domain.Attendance;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Domain;

public sealed class WeekCalculatorTests
{
    [Theory]
    [InlineData("2026-11-30", "2026-11-30")] // Monday is its own week start
    [InlineData("2026-12-02", "2026-11-30")] // Wednesday
    [InlineData("2026-12-06", "2026-11-30")] // Sunday is the last day of a Monday week
    [InlineData("2026-01-01", "2025-12-29")] // week crosses a year boundary
    public void StartOfWeek_WithMondayStart_ReturnsThePrecedingMonday(string date, string expected)
    {
        WeekCalculator.StartOfWeek(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), DayOfWeek.Monday)
            .Should().Be(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("2026-11-29", "2026-11-29")] // Sunday is its own week start
    [InlineData("2026-11-30", "2026-11-29")] // Monday
    [InlineData("2026-12-05", "2026-11-29")] // Saturday is the last day of a Sunday week
    public void StartOfWeek_WithSundayStart_ReturnsThePrecedingSunday(string date, string expected)
    {
        WeekCalculator.StartOfWeek(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), DayOfWeek.Sunday)
            .Should().Be(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void EndOfWeek_WithMondayStart_ReturnsSunday()
    {
        WeekCalculator.EndOfWeek(new DateOnly(2026, 12, 2), DayOfWeek.Monday).Should().Be(new DateOnly(2026, 12, 6));
    }

    [Fact]
    public void DaysOfWeek_ForAnyDate_ReturnsSevenConsecutiveDaysFromTheWeekStart()
    {
        var days = WeekCalculator.DaysOfWeek(new DateOnly(2026, 12, 3), DayOfWeek.Monday);

        days.Should().HaveCount(7);
        days[0].Should().Be(new DateOnly(2026, 11, 30));
        days[6].Should().Be(new DateOnly(2026, 12, 6));
        days.Should().BeInAscendingOrder();
    }
}
