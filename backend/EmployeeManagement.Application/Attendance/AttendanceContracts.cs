using EmployeeManagement.Application.Common;
using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Application.Attendance;

/// <summary>One attendance record. Times are given in UTC and as business-local <c>HH:mm</c> strings (PLAN D-27).</summary>
/// <param name="Id">Record ID.</param>
/// <param name="EmployeeId">Employee ID.</param>
/// <param name="EmployeeNumber">Employee number.</param>
/// <param name="EmployeeName">Employee full name.</param>
/// <param name="AttendanceDate">Business-local date (<c>yyyy-MM-dd</c>).</param>
/// <param name="CheckInAtUtc">Check-in (UTC).</param>
/// <param name="CheckInLocal">Check-in in business time, <c>HH:mm</c>.</param>
/// <param name="CheckOutAtUtc">Check-out (UTC), if any.</param>
/// <param name="CheckOutLocal">Check-out in business time, if any.</param>
/// <param name="WorkedMinutes">Whole minutes worked; null until checked out.</param>
/// <param name="Status"><c>Present</c> or <c>Late</c>.</param>
/// <param name="IsCheckOutMissing">A past day without a check-out (counts 0 minutes until corrected).</param>
/// <param name="IsCorrected">Changed by an admin correction.</param>
/// <param name="RowVersion">Concurrency token for corrections.</param>
public sealed record AttendanceRecordView(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    DateOnly AttendanceDate,
    DateTime CheckInAtUtc,
    string CheckInLocal,
    DateTime? CheckOutAtUtc,
    string? CheckOutLocal,
    int? WorkedMinutes,
    AttendanceStatus Status,
    bool IsCheckOutMissing,
    bool IsCorrected,
    string RowVersion);

/// <summary>Result of a check-in or check-out: the exact message to show, and the record.</summary>
/// <param name="Message">e.g. "Checked in successfully at 8:02 AM."</param>
/// <param name="Record">The saved record.</param>
public sealed record AttendanceActionResponse(string Message, AttendanceRecordView Record);

/// <summary>Everything the employee check-in card needs. All times come from the server (PLAN D-29).</summary>
/// <param name="BusinessDate">Today in the business time zone.</param>
/// <param name="ServerTimeUtc">Server time (UTC) for syncing the live clock.</param>
/// <param name="ServerTimeLocal">Server time in business time, <c>yyyy-MM-ddTHH:mm:ss</c>.</param>
/// <param name="TimeZoneId">e.g. <c>Asia/Dubai</c>.</param>
/// <param name="CheckInWindowStart"><c>HH:mm</c>, e.g. 07:30.</param>
/// <param name="CheckInWindowEnd"><c>HH:mm</c>, e.g. 09:00 (inclusive).</param>
/// <param name="LateAfter"><c>HH:mm</c>, e.g. 08:30.</param>
/// <param name="WindowState"><c>NotOpenYet</c>, <c>Open</c> or <c>Closed</c>.</param>
/// <param name="Record">Today's record, if any.</param>
/// <param name="IsDemoClock">True while the demo clock simulates the time.</param>
public sealed record TodayAttendance(
    DateOnly BusinessDate,
    DateTime ServerTimeUtc,
    string ServerTimeLocal,
    string TimeZoneId,
    string CheckInWindowStart,
    string CheckInWindowEnd,
    string LateAfter,
    WindowState WindowState,
    AttendanceRecordView? Record,
    bool IsDemoClock);

/// <summary>One day of a week view.</summary>
/// <param name="Date">Date.</param>
/// <param name="DayOfWeek">Day name.</param>
/// <param name="Status">Present, Late, Absent, Off, Upcoming or NotCheckedIn.</param>
/// <param name="CheckInLocal">Check-in <c>HH:mm</c>, if any.</param>
/// <param name="CheckOutLocal">Check-out <c>HH:mm</c>, if any.</param>
/// <param name="WorkedMinutes">Minutes worked, if checked out.</param>
/// <param name="IsCheckOutMissing">A past day without a check-out.</param>
public sealed record DaySummary(
    DateOnly Date,
    DayOfWeek DayOfWeek,
    DayStatus Status,
    string? CheckInLocal,
    string? CheckOutLocal,
    int? WorkedMinutes,
    bool IsCheckOutMissing);

/// <summary>An employee's week (PLAN §7.4).</summary>
/// <param name="WeekStart">First day of the week.</param>
/// <param name="WeekEnd">Last day of the week.</param>
/// <param name="TotalWorkedMinutes">Sum of completed days; missing check-outs count 0.</param>
/// <param name="TargetMinutes">Weekly target (progress UI only).</param>
/// <param name="DaysPresent">Days with a check-in.</param>
/// <param name="LateCount">Late check-ins.</param>
/// <param name="MissingCheckOutCount">Past days without a check-out.</param>
/// <param name="Days">Seven days in order.</param>
public sealed record WeeklySummary(
    DateOnly WeekStart,
    DateOnly WeekEnd,
    int TotalWorkedMinutes,
    int TargetMinutes,
    int DaysPresent,
    int LateCount,
    int MissingCheckOutCount,
    IReadOnlyList<DaySummary> Days);

/// <summary>One employee on the admin daily board.</summary>
/// <param name="EmployeeId">Employee ID.</param>
/// <param name="EmployeeNumber">Employee number.</param>
/// <param name="FullName">Full name.</param>
/// <param name="Status">Present, Late, NotCheckedIn, Absent or Off.</param>
/// <param name="AttendanceId">The record, if any (for corrections).</param>
/// <param name="CheckInLocal">Check-in <c>HH:mm</c>.</param>
/// <param name="CheckOutLocal">Check-out <c>HH:mm</c>.</param>
/// <param name="WorkedMinutes">Minutes worked.</param>
/// <param name="IsCheckOutMissing">A past day without a check-out.</param>
public sealed record DailyAttendanceRow(
    Guid EmployeeId,
    string EmployeeNumber,
    string FullName,
    DayStatus Status,
    Guid? AttendanceId,
    string? CheckInLocal,
    string? CheckOutLocal,
    int? WorkedMinutes,
    bool IsCheckOutMissing);

/// <summary>One employee's totals for a week (admin weekly summary).</summary>
/// <param name="EmployeeId">Employee ID.</param>
/// <param name="EmployeeNumber">Employee number.</param>
/// <param name="FullName">Full name.</param>
/// <param name="TotalWorkedMinutes">Completed minutes.</param>
/// <param name="DaysPresent">Days with a check-in.</param>
/// <param name="LateCount">Late check-ins.</param>
/// <param name="MissingCheckOutCount">Past days without a check-out.</param>
public sealed record EmployeeWeeklySummary(
    Guid EmployeeId,
    string EmployeeNumber,
    string FullName,
    int TotalWorkedMinutes,
    int DaysPresent,
    int LateCount,
    int MissingCheckOutCount);

/// <summary>Admin correction of one record (PLAN §7.3). Times are business-local on the record's date.</summary>
/// <param name="CheckInLocal"><c>HH:mm</c>.</param>
/// <param name="CheckOutLocal"><c>HH:mm</c>, after the check-in; omit to clear the check-out.</param>
/// <param name="Reason">5–250 characters; recorded in the audit log.</param>
/// <param name="RowVersion">From the record; a stale value returns 409.</param>
public sealed record CorrectAttendanceRequest(string CheckInLocal, string? CheckOutLocal, string Reason, string RowVersion);

/// <summary>The signed-in employee's history.</summary>
/// <param name="From">First date (inclusive).</param>
/// <param name="To">Last date (inclusive).</param>
/// <param name="Page">1-based page.</param>
/// <param name="PageSize">1–100.</param>
public sealed record MyAttendanceQuery(DateOnly? From = null, DateOnly? To = null, int Page = 1, int PageSize = PagedRequest.DefaultPageSize);

/// <summary>Admin daily board.</summary>
/// <param name="Date">Day to show (default today; not in the future).</param>
/// <param name="Status">Present, Late, NotCheckedIn, Absent or Off.</param>
/// <param name="Search">Name or employee number.</param>
/// <param name="Page">1-based page.</param>
/// <param name="PageSize">1–100.</param>
public sealed record DailyAttendanceQuery(
    DateOnly? Date = null,
    DayStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = PagedRequest.DefaultPageSize);

/// <summary>Admin attendance history.</summary>
/// <param name="From">First date (inclusive).</param>
/// <param name="To">Last date (inclusive).</param>
/// <param name="EmployeeId">One employee.</param>
/// <param name="Status"><c>Present</c> or <c>Late</c>.</param>
/// <param name="Search">Name or employee number.</param>
/// <param name="SortBy">One of: attendanceDate (default), employeeNumber, employeeName, checkInAtUtc, workedMinutes, status.</param>
/// <param name="SortDirection"><c>asc</c> or <c>desc</c> (default).</param>
/// <param name="Page">1-based page.</param>
/// <param name="PageSize">1–100.</param>
public sealed record AttendanceHistoryQuery(
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? EmployeeId = null,
    AttendanceStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    SortDirection SortDirection = SortDirection.Desc,
    int Page = 1,
    int PageSize = PagedRequest.DefaultPageSize);

/// <summary>Admin weekly summary per employee.</summary>
/// <param name="WeekStart">Any date in the week (default this week).</param>
/// <param name="Search">Name or employee number.</param>
/// <param name="Page">1-based page.</param>
/// <param name="PageSize">1–100.</param>
public sealed record WeeklySummaryQuery(DateOnly? WeekStart = null, string? Search = null, int Page = 1, int PageSize = PagedRequest.DefaultPageSize);

public enum ExportFormat
{
    Csv,
    Xlsx,
}

/// <summary>Export with the history filters. A range is required: at most one year and 50,000 rows.</summary>
/// <param name="From">First date (required).</param>
/// <param name="To">Last date (required).</param>
/// <param name="EmployeeId">One employee.</param>
/// <param name="Status"><c>Present</c> or <c>Late</c>.</param>
/// <param name="Search">Name or employee number.</param>
/// <param name="SortBy">Same keys as history.</param>
/// <param name="SortDirection"><c>asc</c> or <c>desc</c>.</param>
/// <param name="Format"><c>csv</c> or <c>xlsx</c>.</param>
public sealed record AttendanceExportQuery(
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? EmployeeId = null,
    AttendanceStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    SortDirection SortDirection = SortDirection.Asc,
    ExportFormat Format = ExportFormat.Csv)
{
    public AttendanceHistoryQuery ToHistoryQuery() => new(From, To, EmployeeId, Status, Search, SortBy, SortDirection);
}

/// <summary>One export row with the columns of PLAN §7.5.</summary>
public sealed record AttendanceExportRow(
    string EmployeeNumber,
    string EmployeeName,
    DateOnly Date,
    string Day,
    string CheckIn,
    string CheckOut,
    string Worked,
    int? WorkedMinutes,
    AttendanceStatus Status,
    bool MissingCheckOut);

/// <summary>A generated file.</summary>
public sealed record ExportFile(byte[] Content, string ContentType, string FileName);
