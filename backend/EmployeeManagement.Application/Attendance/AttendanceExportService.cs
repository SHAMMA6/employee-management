using System.Globalization;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;

namespace EmployeeManagement.Application.Attendance;

/// <summary>CSV/XLSX export of the history filters, capped at one year (validator) and 50,000 rows (PLAN §7.5).</summary>
public sealed class AttendanceExportService(IAttendanceQueries queries, IEnumerable<IAttendanceExporter> exporters)
{
    public const int MaxRows = 50_000;

    public async Task<Result<ExportFile>> ExportAsync(AttendanceExportQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // Ask for one row more than allowed, to detect an oversized export without counting separately.
        var rows = await queries.GetExportRowsAsync(query, MaxRows + 1, cancellationToken);
        if (rows.Count > MaxRows)
        {
            return AttendanceErrors.ExportTooLarge;
        }

        var exporter = exporters.Single(e => e.Format == query.Format);
        var fileName = string.Create(
            CultureInfo.InvariantCulture,
            $"attendance_{query.From:yyyyMMdd}_{query.To:yyyyMMdd}.{exporter.FileExtension}");
        return new ExportFile(exporter.Export(rows), exporter.ContentType, fileName);
    }
}
