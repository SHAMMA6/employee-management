using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Domain.Common;
using EmployeeManagement.Domain.Employees;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Attendance;

/// <summary>
/// Check-in, check-out and admin corrections (PLAN §7.2, §7.3). Time always comes from the server clock in the business time
/// zone; the employee ID always comes from the token (spec §4.2, §6).
/// </summary>
public sealed class AttendanceService(
    IEmployeeRepository employees,
    IAttendanceRepository attendance,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IBusinessClock clock,
    IAuditScope auditScope,
    IOptions<AttendanceOptions> options)
{
    private const string UniqueAttendanceIndex = "UX_Attendance_Employee_Date";

    /// <summary>
    /// Spec §4.2 order (D-18): authenticate → server time in the business zone → active → window → duplicate → insert.
    /// The unique index is the final defense against concurrent duplicates.
    /// </summary>
    public async Task<Result<AttendanceActionResponse>> CheckInAsync(CancellationToken cancellationToken)
    {
        if (currentUser.EmployeeId is not { } employeeId)
        {
            return AttendanceErrors.ProfileMissing;
        }

        var now = clock.Now();
        var settings = options.Value;
        var window = settings.ToCheckInWindow();
        var employee = await employees.GetByIdAsync(employeeId, cancellationToken); // null when soft-deleted
        var isActive = employee is { IsActive: true };

        // Only ask the database about duplicates when that rule can still decide the outcome.
        var alreadyCheckedIn = isActive
            && window.Contains(now.Time)
            && await attendance.ExistsForDateAsync(employeeId, now.Date, cancellationToken);

        var decision = CheckInPolicy.Evaluate(now.Time, isActive, alreadyCheckedIn, window);
        switch (decision.Outcome)
        {
            case CheckInOutcome.AccountInactive:
                return AttendanceErrors.AccountInactive;
            case CheckInOutcome.OutsideWindow:
                return AttendanceErrors.OutsideWindow(settings);
            case CheckInOutcome.AlreadyCheckedIn:
                return AttendanceErrors.AlreadyCheckedIn;
            default:
                break;
        }

        var status = decision.Status!.Value;
        var record = AttendanceRecord.CheckIn(employeeId, now.Date, now.Utc, status);
        attendance.Add(record);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception) when (exception.ConstraintName == UniqueAttendanceIndex)
        {
            // A concurrent request won the race between the duplicate check and the insert.
            return AttendanceErrors.AlreadyCheckedIn;
        }

        return new AttendanceActionResponse(AttendanceMessages.CheckedIn(now.Time, status), View(record, employee!, now.Date));
    }

    /// <summary>D-06: once per day, on the check-in's business date, any time after the check-in.</summary>
    public async Task<Result<AttendanceActionResponse>> CheckOutAsync(CancellationToken cancellationToken)
    {
        if (currentUser.EmployeeId is not { } employeeId)
        {
            return AttendanceErrors.ProfileMissing;
        }

        var now = clock.Now();
        if (await employees.GetByIdAsync(employeeId, cancellationToken) is not { IsActive: true } employee)
        {
            return AttendanceErrors.AccountInactive;
        }

        if (await attendance.GetForDateAsync(employeeId, now.Date, cancellationToken) is not { } record)
        {
            return AttendanceErrors.NotCheckedIn;
        }

        if (record.IsCheckedOut || now.Utc <= record.CheckInAtUtc)
        {
            return AttendanceErrors.AlreadyCheckedOut;
        }

        record.CheckOut(now.Utc);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // A parallel check-out saved first.
            return AttendanceErrors.AlreadyCheckedOut;
        }

        return new AttendanceActionResponse(AttendanceMessages.CheckedOut(now.Time, record.WorkedMinutes!.Value), View(record, employee, now.Date));
    }

    /// <summary>Admin correction on the record's own date; recomputes minutes and status; audited with old and new values.</summary>
    public async Task<Result<AttendanceRecordView>> CorrectAsync(Guid id, CorrectAttendanceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await attendance.GetByIdAsync(id, cancellationToken) is not { } record
            || await employees.GetByIdAsync(record.EmployeeId, cancellationToken) is not { } employee)
        {
            return AttendanceErrors.NotFound;
        }

        if (!RowVersionCodec.TryDecode(request.RowVersion, out var rowVersion) || !rowVersion.AsSpan().SequenceEqual(record.RowVersion))
        {
            return AttendanceErrors.ConcurrencyConflict;
        }

        // The validator already checks the formats; the service still refuses to guess (a failed parse would mean midnight,
        // or silently clearing the check-out).
        if (!LocalTimeParser.TryParse(request.CheckInLocal, out var checkInLocal))
        {
            return InvalidTime("checkInLocal", "Check-in time must use the HH:mm format.");
        }

        TimeOnly? checkOutLocal = null;
        if (!string.IsNullOrWhiteSpace(request.CheckOutLocal))
        {
            if (!LocalTimeParser.TryParse(request.CheckOutLocal, out var parsedOut))
            {
                return InvalidTime("checkOutLocal", "Check-out time must use the HH:mm format.");
            }

            checkOutLocal = parsedOut;
        }

        var checkInUtc = clock.ToUtc(record.AttendanceDate, checkInLocal);
        DateTime? checkOutUtc = checkOutLocal is { } outTime ? clock.ToUtc(record.AttendanceDate, outTime) : null;

        var now = clock.Now();
        if (checkInUtc > now.Utc || checkOutUtc > now.Utc)
        {
            return InvalidTime(checkOutUtc > now.Utc ? "checkOutLocal" : "checkInLocal", "Times cannot be in the future.");
        }

        var before = Snapshot(record);
        record.Correct(
            checkInUtc,
            checkOutUtc,
            options.Value.ToCheckInWindow().StatusFor(checkInLocal),
            request.Reason,
            currentUser.UserId ?? SystemUser.Id,
            now.Utc);

        var after = Snapshot(record);
        after["Reason"] = record.CorrectionReason;
        auditScope.Record(AuditAction.AttendanceCorrected, nameof(AttendanceRecord), id.ToString(), before, after);

        attendance.UseClientRowVersion(record, rowVersion);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return AttendanceErrors.ConcurrencyConflict;
        }

        return View(record, employee, now.Date);
    }

    private static Error InvalidTime(string field, string message) =>
        Error.Validation(
            Common.ErrorCodes.ValidationFailed,
            Common.ErrorCodes.ValidationFailedMessage,
            new Dictionary<string, string[]> { [field] = [message] });

    private Dictionary<string, object?> Snapshot(AttendanceRecord record) => new()
    {
        ["CheckIn"] = AttendanceViews.LocalTime(record.CheckInAtUtc, clock),
        ["CheckOut"] = record.CheckOutAtUtc is { } checkOut ? AttendanceViews.LocalTime(checkOut, clock) : null,
        ["WorkedMinutes"] = record.WorkedMinutes,
        ["Status"] = record.Status.ToString(),
    };

    private AttendanceRecordView View(AttendanceRecord record, Employee employee, DateOnly today) =>
        AttendanceViews.ToView(AttendanceViews.FromRecord(record, employee.EmployeeNumber, employee.FullName), clock, today);
}
