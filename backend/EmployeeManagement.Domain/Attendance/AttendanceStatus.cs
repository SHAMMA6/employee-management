namespace EmployeeManagement.Domain.Attendance;

/// <summary>Status of a recorded check-in. Stored as a string.</summary>
public enum AttendanceStatus
{
    /// <summary>Checked in on time (at or before the late threshold).</summary>
    Present,

    /// <summary>Checked in after the late threshold but inside the window (PLAN D-03).</summary>
    Late,
}
