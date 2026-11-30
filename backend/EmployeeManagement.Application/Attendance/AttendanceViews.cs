using System.Globalization;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Application.Attendance;

/// <summary>Raw attendance data as stored, before formatting.</summary>
public sealed record AttendanceDay(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    DateOnly AttendanceDate,
    DateTime CheckInAtUtc,
    DateTime? CheckOutAtUtc,
    int? WorkedMinutes,
    AttendanceStatus Status,
    bool IsCorrected,
    byte[] RowVersion);

/// <summary>Formats stored attendance for the API: business-local <c>HH:mm</c> strings and the missing-check-out flag.</summary>
public static class AttendanceViews
{
    public static AttendanceRecordView ToView(AttendanceDay day, IBusinessClock clock, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(day);
        ArgumentNullException.ThrowIfNull(clock);
        return new AttendanceRecordView(
            day.Id,
            day.EmployeeId,
            day.EmployeeNumber,
            day.EmployeeName,
            day.AttendanceDate,
            day.CheckInAtUtc,
            LocalTime(day.CheckInAtUtc, clock),
            day.CheckOutAtUtc,
            day.CheckOutAtUtc is { } checkOut ? LocalTime(checkOut, clock) : null,
            day.WorkedMinutes,
            day.Status,
            IsCheckOutMissing(day.CheckOutAtUtc, day.AttendanceDate, today),
            day.IsCorrected,
            RowVersionCodec.Encode(day.RowVersion));
    }

    public static AttendanceDay FromRecord(AttendanceRecord record, string employeeNumber, string employeeName)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new AttendanceDay(
            record.Id,
            record.EmployeeId,
            employeeNumber,
            employeeName,
            record.AttendanceDate,
            record.CheckInAtUtc,
            record.CheckOutAtUtc,
            record.WorkedMinutes,
            record.Status,
            record.IsCorrected,
            record.RowVersion);
    }

    /// <summary>D-06: a past date without a check-out. Today is never "missing" yet.</summary>
    public static bool IsCheckOutMissing(DateTime? checkOutAtUtc, DateOnly attendanceDate, DateOnly today) =>
        checkOutAtUtc is null && attendanceDate < today;

    public static string LocalTime(DateTime utc, IBusinessClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return clock.ToLocal(utc).ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    public static string Clock(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"8:59" for 539 minutes (export column "Worked (h:mm)").</summary>
    public static string HoursMinutes(int? minutes) =>
        minutes is { } value ? $"{value / 60}:{value % 60:00}" : string.Empty;

    public static TodayAttendance Today(BusinessNow now, AttendanceOptions options, IBusinessClock clock, AttendanceRecordView? record)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        return new TodayAttendance(
            now.Date,
            now.Utc,
            now.Local.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
            options.TimeZoneId,
            Clock(options.CheckInWindowStart),
            Clock(options.CheckInWindowEnd),
            Clock(options.LateAfter),
            DayStatusRules.WindowStateAt(now.Time, options.ToCheckInWindow()),
            record,
            clock.IsDemoTime);
    }
}
