using EmployeeManagement.Application.Options;
using EmployeeManagement.Infrastructure.Time;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace EmployeeManagement.Tests.Unit.Infrastructure;

/// <summary>Business time zone handling (PLAN D-04, §10.1 extras: UTC→Dubai conversion around UTC midnight).</summary>
public sealed class BusinessClockTests
{
    [Fact]
    public void Now_At2000Utc_IsMidnightOfTheNextBusinessDayInDubai()
    {
        var clock = CreateClock(new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero));

        var now = clock.Now();

        now.Date.Should().Be(new DateOnly(2026, 12, 1));
        now.Time.Should().Be(new TimeOnly(0, 0));
        now.Utc.Should().Be(new DateTime(2026, 11, 30, 20, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Now_At1959Utc_IsStillTheSameBusinessDay()
    {
        var clock = CreateClock(new DateTimeOffset(2026, 11, 30, 19, 59, 59, TimeSpan.Zero));

        clock.Now().Date.Should().Be(new DateOnly(2026, 11, 30));
    }

    [Fact]
    public void Now_TruncatesTheLocalTimeToWholeSecondsButKeepsFullUtcPrecision()
    {
        var utc = new DateTimeOffset(2026, 12, 2, 5, 0, 0, TimeSpan.Zero).AddMilliseconds(900);
        var clock = CreateClock(utc);

        var now = clock.Now();

        now.Time.Should().Be(new TimeOnly(9, 0, 0));
        now.Utc.Should().Be(utc.UtcDateTime);
    }

    [Fact]
    public void ToUtc_ConvertsBusinessLocalTime()
    {
        var clock = CreateClock(DateTimeOffset.UnixEpoch);

        var utc = clock.ToUtc(new DateOnly(2026, 12, 2), new TimeOnly(8, 0));

        utc.Should().Be(new DateTime(2026, 12, 2, 4, 0, 0, DateTimeKind.Utc));
        utc.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void ToBusinessDate_AroundUtcMidnight_UsesTheBusinessTimeZone()
    {
        var clock = CreateClock(DateTimeOffset.UnixEpoch);

        clock.ToBusinessDate(new DateTime(2026, 12, 1, 21, 30, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 12, 2));
    }

    [Fact]
    public void ToLocal_WithNonUtcValue_Throws()
    {
        var clock = CreateClock(DateTimeOffset.UnixEpoch);

        clock.Invoking(c => c.ToLocal(new DateTime(2026, 12, 2, 8, 0, 0, DateTimeKind.Unspecified)))
            .Should().Throw<ArgumentException>();
    }

    private static BusinessClock CreateClock(DateTimeOffset utcNow) =>
        new(new FakeTimeProvider(utcNow), Microsoft.Extensions.Options.Options.Create(new AttendanceOptions { TimeZoneId = "Asia/Dubai" }));
}
