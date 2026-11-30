using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Attendance;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Infrastructure.Persistence.Repositories;

internal sealed class AttendanceRepository(AppDbContext dbContext) : IAttendanceRepository
{
    public Task<AttendanceRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.AttendanceRecords.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<AttendanceRecord?> GetForDateAsync(Guid employeeId, DateOnly attendanceDate, CancellationToken cancellationToken) =>
        dbContext.AttendanceRecords.FirstOrDefaultAsync(
            a => a.EmployeeId == employeeId && a.AttendanceDate == attendanceDate,
            cancellationToken);

    public Task<bool> ExistsForDateAsync(Guid employeeId, DateOnly attendanceDate, CancellationToken cancellationToken) =>
        dbContext.AttendanceRecords.AnyAsync(
            a => a.EmployeeId == employeeId && a.AttendanceDate == attendanceDate,
            cancellationToken);

    public void Add(AttendanceRecord record) => dbContext.AttendanceRecords.Add(record);

    public void UseClientRowVersion(AttendanceRecord record, byte[] rowVersion) =>
        dbContext.Entry(record).Property(a => a.RowVersion).OriginalValue = rowVersion;
}
