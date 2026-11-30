using System.Globalization;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Audit;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Domain.Attendance;
using FluentValidation;

namespace EmployeeManagement.Application.Attendance;

/// <summary>Whitelisted sort keys for attendance history and export (PLAN §8 S10).</summary>
public static class AttendanceSort
{
    public const string AttendanceDate = "attendanceDate";
    public const string EmployeeNumber = "employeeNumber";
    public const string EmployeeName = "employeeName";
    public const string CheckInAtUtc = "checkInAtUtc";
    public const string WorkedMinutes = "workedMinutes";
    public const string Status = "status";

    public const string Default = AttendanceDate;

    public static readonly IReadOnlyList<string> Fields = [AttendanceDate, EmployeeNumber, EmployeeName, CheckInAtUtc, WorkedMinutes, Status];

    public static bool IsAllowed(string? sortBy) => sortBy is null || Fields.Contains(sortBy, StringComparer.OrdinalIgnoreCase);

    public static string Resolve(string? sortBy) =>
        Fields.FirstOrDefault(f => string.Equals(f, sortBy, StringComparison.OrdinalIgnoreCase)) ?? Default;
}

/// <summary>Business-local clock times typed by an admin (<c>HH:mm</c> or <c>HH:mm:ss</c>).</summary>
public static class LocalTimeParser
{
    private static readonly string[] Formats = ["HH:mm", "HH:mm:ss"];

    public static bool TryParse(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value?.Trim(), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
}

public sealed class CorrectAttendanceRequestValidator : AbstractValidator<CorrectAttendanceRequest>
{
    public CorrectAttendanceRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.CheckInLocal)
            .NotEmpty().WithMessage("Check-in time is required.")
            .Must(v => LocalTimeParser.TryParse(v, out _)).WithMessage("Check-in time must use the HH:mm format.");

        RuleFor(r => r.CheckOutLocal)
            .Must(v => LocalTimeParser.TryParse(v, out _)).WithMessage("Check-out time must use the HH:mm format.")
            .Must((request, checkOut) =>
                !LocalTimeParser.TryParse(request.CheckInLocal, out var checkIn)
                || (LocalTimeParser.TryParse(checkOut, out var outTime) && outTime > checkIn))
            .WithMessage("Check-out must be after check-in.")
            .When(r => !string.IsNullOrWhiteSpace(r.CheckOutLocal));

        RuleFor(r => r.Reason)
            .NotEmpty().WithMessage("A reason is required.")
            .Must(v => v.Trim().Length is >= AttendanceRecord.CorrectionReasonMinLength and <= AttendanceRecord.CorrectionReasonMaxLength)
            .WithMessage($"The reason must be {AttendanceRecord.CorrectionReasonMinLength} to {AttendanceRecord.CorrectionReasonMaxLength} characters.");

        RuleFor(r => r.RowVersion)
            .NotEmpty().WithMessage("Row version is required.")
            .Must(v => RowVersionCodec.TryDecode(v, out _)).WithMessage("Row version is invalid.");
    }
}

public sealed class MyAttendanceQueryValidator : AbstractValidator<MyAttendanceQuery>
{
    public MyAttendanceQueryValidator()
    {
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From!.Value)
            .When(q => q.From is not null && q.To is not null).WithMessage("'To' must be on or after 'From'.");
    }
}

public sealed class DailyAttendanceQueryValidator : AbstractValidator<DailyAttendanceQuery>
{
    public DailyAttendanceQueryValidator(IBusinessClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        RuleFor(q => q.Date).Must(d => d is null || d <= clock.Now().Date).WithMessage("The date cannot be in the future.");
        RuleFor(q => q.Status).Must(s => s is null or not DayStatus.Upcoming).WithMessage("Status must be Present, Late, NotCheckedIn, Absent or Off.");
        RuleFor(q => q.Search).MaximumLength(100);
    }
}

public sealed class AttendanceHistoryQueryValidator : AbstractValidator<AttendanceHistoryQuery>
{
    public AttendanceHistoryQueryValidator()
    {
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From!.Value)
            .When(q => q.From is not null && q.To is not null).WithMessage("'To' must be on or after 'From'.");
        RuleFor(q => q.SortBy).Must(AttendanceSort.IsAllowed)
            .WithMessage($"Sort by must be one of: {string.Join(", ", AttendanceSort.Fields)}.");
        RuleFor(q => q.Search).MaximumLength(100);
    }
}

/// <summary>Export needs a range of at most one year (PLAN §7.5); the 50,000-row cap is checked when querying.</summary>
public sealed class AttendanceExportQueryValidator : AbstractValidator<AttendanceExportQuery>
{
    public const int MaxRangeDays = 366;

    public AttendanceExportQueryValidator()
    {
        RuleFor(q => q.From).NotNull().WithMessage("'From' is required for an export.");
        RuleFor(q => q.To).NotNull().WithMessage("'To' is required for an export.");
        RuleFor(q => q.To)
            .Must((q, to) => to!.Value >= q.From!.Value).WithMessage("'To' must be on or after 'From'.")
            .Must((q, to) => to!.Value.DayNumber - q.From!.Value.DayNumber < MaxRangeDays).WithMessage("The export range can be at most one year.")
            .When(q => q.From is not null && q.To is not null);
        RuleFor(q => q.SortBy).Must(AttendanceSort.IsAllowed)
            .WithMessage($"Sort by must be one of: {string.Join(", ", AttendanceSort.Fields)}.");
        RuleFor(q => q.Format).IsInEnum().WithMessage("Format must be csv or xlsx.");
    }
}

public sealed class AuditLogQueryValidator : AbstractValidator<AuditLogQuery>
{
    public AuditLogQueryValidator()
    {
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From!.Value)
            .When(q => q.From is not null && q.To is not null).WithMessage("'To' must be on or after 'From'.");
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.EntityName).MaximumLength(100);
    }
}
