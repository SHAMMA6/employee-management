using System.Globalization;
using EmployeeManagement.Application.Auth;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Application.Attendance;

/// <summary>Attendance errors with the exact spec messages (PLAN §6.4).</summary>
public static class AttendanceErrors
{
    public const string AlreadyCheckedInMessage = "You have already checked in today.";

    public static readonly Error AlreadyCheckedIn = Error.Conflict("attendance.already_checked_in", AlreadyCheckedInMessage);

    /// <summary>Same code and exact text as login (spec message).</summary>
    public static readonly Error AccountInactive = AuthErrors.AccountInactive;

    public static readonly Error ProfileMissing =
        Error.Forbidden("employee.profile_missing", "Your account is not linked to an employee profile.");

    public static readonly Error NotCheckedIn = Error.Conflict("attendance.not_checked_in", "You have not checked in today.");

    public static readonly Error AlreadyCheckedOut = Error.Conflict("attendance.already_checked_out", "You have already checked out today.");

    public static readonly Error NotFound = Error.NotFound("attendance.not_found", "Attendance record not found.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("attendance.concurrency_conflict", "This attendance record was changed by someone else. Reload and try again.");

    public static readonly Error ExportTooLarge = Error.Validation(
        "attendance.export_too_large",
        $"The export is limited to {AttendanceExportService.MaxRows:N0} rows. Narrow the filters.");

    /// <summary>
    /// "Check-in is allowed only between 7:30 AM and 9:00 AM." Built from the configured window, so the text stays correct
    /// if the window changes.
    /// </summary>
    public static Error OutsideWindow(AttendanceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Error.BusinessRule(
            "attendance.outside_window",
            $"Check-in is allowed only between {AttendanceMessages.Time(options.CheckInWindowStart)} and {AttendanceMessages.Time(options.CheckInWindowEnd)}.");
    }
}

/// <summary>Success messages (PLAN §6.4).</summary>
public static class AttendanceMessages
{
    /// <summary>"Checked in successfully at 8:02 AM." plus " You are marked late." when late.</summary>
    public static string CheckedIn(TimeOnly localTime, AttendanceStatus status) =>
        $"Checked in successfully at {Time(localTime)}." + (status == AttendanceStatus.Late ? " You are marked late." : string.Empty);

    /// <summary>"Checked out at 5:04 PM. You worked 8h 59m today."</summary>
    public static string CheckedOut(TimeOnly localTime, int workedMinutes) =>
        $"Checked out at {Time(localTime)}. You worked {Duration(workedMinutes)} today.";

    public static string Time(TimeOnly time) => time.ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static string Duration(int minutes) => $"{minutes / 60}h {minutes % 60}m";
}
