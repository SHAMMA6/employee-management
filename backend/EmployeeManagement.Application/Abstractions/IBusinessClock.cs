namespace EmployeeManagement.Application.Abstractions;

/// <summary>"Now" in the business time zone. <see cref="Time"/> is truncated to whole seconds (PLAN D-02).</summary>
public readonly record struct BusinessNow(DateTime Utc, DateTime Local, DateOnly Date, TimeOnly Time);

/// <summary>
/// The only source of current time for business rules (PLAN §4.3). Backed by <see cref="TimeProvider"/>, so tests and the
/// demo clock can control it. Never use <c>DateTime.Now</c>/<c>UtcNow</c> in application code.
/// </summary>
public interface IBusinessClock
{
    TimeZoneInfo TimeZone { get; }

    /// <summary>True while the demo clock is simulating a different time (PLAN D-23); shown as a banner in the UI.</summary>
    bool IsDemoTime { get; }

    BusinessNow Now();

    /// <summary>Converts a business-local date and time to UTC.</summary>
    DateTime ToUtc(DateOnly date, TimeOnly time);

    /// <summary>Converts a UTC timestamp to business-local time.</summary>
    DateTime ToLocal(DateTime utc);

    /// <summary>The business-local date of a UTC timestamp.</summary>
    DateOnly ToBusinessDate(DateTime utc);
}
