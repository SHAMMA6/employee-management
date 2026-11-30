using EmployeeManagement.Infrastructure.Time;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace EmployeeManagement.Tests.Unit.Infrastructure;

public sealed class AdjustableTimeProviderTests
{
    private static readonly DateTimeOffset RealNow = new(2026, 11, 30, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SetUtcNow_ShiftsTimeAndKeepsItMoving()
    {
        var real = new FakeTimeProvider(RealNow);
        var demo = new AdjustableTimeProvider(real);
        var target = new DateTimeOffset(2026, 12, 2, 4, 0, 0, TimeSpan.Zero);

        demo.SetUtcNow(target);
        real.Advance(TimeSpan.FromMinutes(5));

        demo.GetUtcNow().Should().Be(target.AddMinutes(5));
        demo.IsAdjusted.Should().BeTrue();
    }

    [Fact]
    public void Reset_ReturnsToRealTime()
    {
        var real = new FakeTimeProvider(RealNow);
        var demo = new AdjustableTimeProvider(real);
        demo.SetUtcNow(RealNow.AddDays(3));

        demo.Reset();

        demo.GetUtcNow().Should().Be(RealNow);
        demo.IsAdjusted.Should().BeFalse();
    }
}
