using EmployeeManagement.Domain.Attendance;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Options;

/// <summary>Attendance rules (appsettings section <c>Attendance</c>; PLAN D-02..D-05, §11.1).</summary>
public sealed class AttendanceOptions
{
    public const string SectionName = "Attendance";

    /// <summary>IANA time zone ID, e.g. <c>Asia/Dubai</c>. Works on Windows (ICU) and Linux containers.</summary>
    public string TimeZoneId { get; set; } = "Asia/Dubai";

    public TimeOnly CheckInWindowStart { get; set; } = new(7, 30);

    /// <summary>Inclusive at second precision: 09:00:00.9 is accepted, 09:00:01 is not.</summary>
    public TimeOnly CheckInWindowEnd { get; set; } = new(9, 0);

    /// <summary>Check-ins strictly after this time are <c>Late</c>.</summary>
    public TimeOnly LateAfter { get; set; } = new(8, 30);

    public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Monday;

    /// <summary>Used for Absent/Off display and the dashboard only; check-in itself is allowed any day.</summary>
    public IList<DayOfWeek> WorkingDays { get; set; } = [];

    public int WeeklyTargetHours { get; set; } = 40;

    public CheckInWindow ToCheckInWindow() => new(CheckInWindowStart, CheckInWindowEnd, LateAfter);
}

public sealed class AttendanceOptionsValidator : IValidateOptions<AttendanceOptions>
{
    public ValidateOptionsResult Validate(string? name, AttendanceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var result = new ValidateOptionsResultBuilder();

        if (string.IsNullOrWhiteSpace(options.TimeZoneId) || !TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZoneId, out _))
        {
            result.AddError($"'{options.TimeZoneId}' is not a known time zone ID.", nameof(options.TimeZoneId));
        }

        if (options.CheckInWindowStart >= options.CheckInWindowEnd)
        {
            result.AddError("The check-in window must start before it ends.", nameof(options.CheckInWindowStart));
        }

        if (options.LateAfter < options.CheckInWindowStart || options.LateAfter > options.CheckInWindowEnd)
        {
            result.AddError("LateAfter must be inside the check-in window.", nameof(options.LateAfter));
        }

        if (!Enum.IsDefined(options.WeekStartsOn))
        {
            result.AddError("WeekStartsOn must be a day of the week.", nameof(options.WeekStartsOn));
        }

        if (options.WorkingDays is not { Count: > 0 } || options.WorkingDays.Distinct().Count() != options.WorkingDays.Count)
        {
            result.AddError("WorkingDays must list at least one day, without duplicates.", nameof(options.WorkingDays));
        }

        if (options.WeeklyTargetHours is < 1 or > 168)
        {
            result.AddError("WeeklyTargetHours must be between 1 and 168.", nameof(options.WeeklyTargetHours));
        }

        return result.Build();
    }
}
