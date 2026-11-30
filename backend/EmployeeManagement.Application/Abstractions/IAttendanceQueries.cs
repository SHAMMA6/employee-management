using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Audit;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Dashboard;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>Read side for attendance (no-tracking projections). Self-service methods take the ID from the token.</summary>
public interface IAttendanceQueries
{
    Task<TodayAttendance> GetTodayAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<PagedResult<AttendanceRecordView>> GetMyAttendanceAsync(Guid employeeId, MyAttendanceQuery query, CancellationToken cancellationToken);

    Task<WeeklySummary> GetWeeklySummaryAsync(Guid employeeId, DateOnly? anyDateInWeek, CancellationToken cancellationToken);

    Task<PagedResult<DailyAttendanceRow>> GetDailyBoardAsync(DailyAttendanceQuery query, CancellationToken cancellationToken);

    Task<PagedResult<AttendanceRecordView>> GetHistoryAsync(AttendanceHistoryQuery query, CancellationToken cancellationToken);

    Task<PagedResult<EmployeeWeeklySummary>> GetWeeklySummariesAsync(WeeklySummaryQuery query, CancellationToken cancellationToken);

    /// <summary>Up to <paramref name="limit"/> rows for the export, in the requested order.</summary>
    Task<IReadOnlyList<AttendanceExportRow>> GetExportRowsAsync(AttendanceExportQuery query, int limit, CancellationToken cancellationToken);

    Task<AttendanceRecordView?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}

public interface IDashboardQueries
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken);
}

public interface IAuditLogQueries
{
    Task<PagedResult<AuditLogItem>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken);
}

/// <summary>Writes export rows in one file format (PLAN §7.5).</summary>
public interface IAttendanceExporter
{
    ExportFormat Format { get; }

    string ContentType { get; }

    string FileExtension { get; }

    byte[] Export(IReadOnlyList<AttendanceExportRow> rows);
}
