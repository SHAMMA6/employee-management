using EmployeeManagement.Domain.Common;

namespace EmployeeManagement.Domain.Attendance;

/// <summary>One employee's attendance for one business-local date (D-01: check-in plus optional check-out).</summary>
public sealed class AttendanceRecord : EntityBase
{
    public const int CorrectionReasonMinLength = 5;
    public const int CorrectionReasonMaxLength = 250;

    private AttendanceRecord()
    {
    }

    public Guid EmployeeId { get; private set; }

    /// <summary>The business-local date (Attendance:TimeZoneId), not the UTC date.</summary>
    public DateOnly AttendanceDate { get; private set; }

    public DateTime CheckInAtUtc { get; private set; }

    public DateTime? CheckOutAtUtc { get; private set; }

    /// <summary>Whole minutes between check-in and check-out; <see langword="null"/> until checked out.</summary>
    public int? WorkedMinutes { get; private set; }

    public AttendanceStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public Guid? CorrectedByUserId { get; private set; }

    public string? CorrectionReason { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public bool IsCheckedOut => CheckOutAtUtc is not null;

    public bool IsCorrected => CorrectedByUserId is not null;

    public static AttendanceRecord CheckIn(Guid employeeId, DateOnly attendanceDate, DateTime checkInAtUtc, AttendanceStatus status)
    {
        var checkIn = Guard.Utc(checkInAtUtc, nameof(checkInAtUtc));
        return new AttendanceRecord
        {
            EmployeeId = Guard.NotEmpty(employeeId, nameof(employeeId)),
            AttendanceDate = attendanceDate,
            CheckInAtUtc = checkIn,
            Status = status,
            CreatedAtUtc = checkIn,
        };
    }

    public void CheckOut(DateTime checkOutAtUtc)
    {
        if (IsCheckedOut)
        {
            throw new DomainException("The employee has already checked out.");
        }

        var checkOut = Guard.Utc(checkOutAtUtc, nameof(checkOutAtUtc));
        WorkedMinutes = CalculateWorkedMinutes(CheckInAtUtc, checkOut);
        CheckOutAtUtc = checkOut;
        UpdatedAtUtc = checkOut;
    }

    /// <summary>
    /// Admin correction (PLAN §7.3). The caller validates that both times fall on <see cref="AttendanceDate"/> in the
    /// business time zone and recomputes the status from the check-in window.
    /// </summary>
    public void Correct(
        DateTime checkInAtUtc,
        DateTime? checkOutAtUtc,
        AttendanceStatus status,
        string reason,
        Guid correctedByUserId,
        DateTime correctedAtUtc)
    {
        var checkIn = Guard.Utc(checkInAtUtc, nameof(checkInAtUtc));
        DateTime? checkOut = checkOutAtUtc is { } value ? Guard.Utc(value, nameof(checkOutAtUtc)) : null;
        int? workedMinutes = checkOut is { } end ? CalculateWorkedMinutes(checkIn, end) : null;
        var correctionReason = Guard.RequiredText(reason, "Correction reason", CorrectionReasonMaxLength, CorrectionReasonMinLength);

        CheckInAtUtc = checkIn;
        CheckOutAtUtc = checkOut;
        WorkedMinutes = workedMinutes;
        Status = status;
        CorrectionReason = correctionReason;
        CorrectedByUserId = Guard.NotEmpty(correctedByUserId, nameof(correctedByUserId));
        UpdatedAtUtc = Guard.Utc(correctedAtUtc, nameof(correctedAtUtc));
    }

    /// <summary>Whole minutes, rounded down: 8 h 59 min 59 s counts as 539 minutes.</summary>
    public static int CalculateWorkedMinutes(DateTime checkInAtUtc, DateTime checkOutAtUtc)
    {
        if (checkOutAtUtc <= checkInAtUtc)
        {
            throw new DomainException("Check-out must be after check-in.");
        }

        return (int)Math.Floor((checkOutAtUtc - checkInAtUtc).TotalMinutes);
    }
}
