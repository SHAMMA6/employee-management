namespace EmployeeManagement.Infrastructure.Time;

/// <summary>
/// Demo clock (PLAN D-23): real time shifted by an offset, so the check-in window can be shown at any hour. Registered only
/// when <c>DemoClock:Enabled</c> is true; startup guards refuse it in Production.
/// </summary>
public sealed class AdjustableTimeProvider(TimeProvider inner) : TimeProvider
{
    private long _offsetTicks;

    public TimeSpan Offset => TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public bool IsAdjusted => Offset != TimeSpan.Zero;

    public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

    public override long TimestampFrequency => inner.TimestampFrequency;

    public override DateTimeOffset GetUtcNow() => inner.GetUtcNow() + Offset;

    public override long GetTimestamp() => inner.GetTimestamp();

    /// <summary>Makes "now" equal to <paramref name="utcNow"/>; time keeps moving forward from there.</summary>
    public void SetUtcNow(DateTimeOffset utcNow) =>
        Interlocked.Exchange(ref _offsetTicks, (utcNow - inner.GetUtcNow()).Ticks);

    public void Reset() => Interlocked.Exchange(ref _offsetTicks, 0);
}
