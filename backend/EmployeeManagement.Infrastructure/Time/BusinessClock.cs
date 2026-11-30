using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Time;

/// <summary>Business time from <see cref="TimeProvider"/> in <c>Attendance:TimeZoneId</c> (PLAN D-04).</summary>
public sealed class BusinessClock : IBusinessClock
{
    private readonly TimeProvider _timeProvider;

    public BusinessClock(TimeProvider timeProvider, IOptions<AttendanceOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _timeProvider = timeProvider;
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);
    }

    public TimeZoneInfo TimeZone { get; }

    public bool IsDemoTime => _timeProvider is AdjustableTimeProvider { IsAdjusted: true };

    public BusinessNow Now()
    {
        var utc = _timeProvider.GetUtcNow().UtcDateTime;
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZone);
        return new BusinessNow(
            utc,
            local,
            DateOnly.FromDateTime(local),
            CheckInWindow.TruncateToSeconds(TimeOnly.FromDateTime(local)));
    }

    public DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), TimeZone);

    public DateTime ToLocal(DateTime utc)
    {
        if (utc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("The value must be a UTC timestamp.", nameof(utc));
        }

        return TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZone);
    }

    public DateOnly ToBusinessDate(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));
}
