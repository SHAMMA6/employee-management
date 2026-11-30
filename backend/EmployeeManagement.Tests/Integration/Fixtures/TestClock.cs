namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>
/// A <see cref="TimeProvider"/> the shared fixture can set to any instant, forwards or backwards, between tests.
/// (<c>FakeTimeProvider</c> refuses to go back in time.)
/// </summary>
public sealed class TestClock(DateTimeOffset utcNow) : TimeProvider
{
    private long _utcTicks = utcNow.UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);

    public void SetUtcNow(DateTimeOffset value) => Interlocked.Exchange(ref _utcTicks, value.UtcTicks);

    public void Advance(TimeSpan delta) => Interlocked.Add(ref _utcTicks, delta.Ticks);
}
