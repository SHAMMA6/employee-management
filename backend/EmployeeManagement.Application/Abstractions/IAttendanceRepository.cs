using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>Command-side access to attendance records.</summary>
public interface IAttendanceRepository
{
    Task<AttendanceRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The employee's tracked record for a business-local date, if any.</summary>
    Task<AttendanceRecord?> GetForDateAsync(Guid employeeId, DateOnly attendanceDate, CancellationToken cancellationToken);

    Task<bool> ExistsForDateAsync(Guid employeeId, DateOnly attendanceDate, CancellationToken cancellationToken);

    void Add(AttendanceRecord record);
}
