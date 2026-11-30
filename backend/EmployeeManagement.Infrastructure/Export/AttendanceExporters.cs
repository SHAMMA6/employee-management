using System.Globalization;
using ClosedXML.Excel;
using CsvHelper;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Domain.Attendance;

namespace EmployeeManagement.Infrastructure.Export;

internal static class ExportColumns
{
    public static readonly string[] Headers =
        ["Employee No", "Employee Name", "Date", "Day", "Check-in", "Check-out", "Worked (h:mm)", "Worked minutes", "Status", "Missing check-out"];
}

/// <summary>
/// CSV per RFC 4180 with a UTF-8 BOM (so Excel shows Arabic names correctly) and a formula-injection guard: cells starting
/// with <c>= + - @ \t \r</c> are prefixed with <c>'</c> so spreadsheets treat them as text (PLAN §7.5).
/// </summary>
internal sealed class CsvAttendanceExporter : IAttendanceExporter
{
    public ExportFormat Format => ExportFormat.Csv;

    public string ContentType => "text/csv; charset=utf-8";

    public string FileExtension => "csv";

    public byte[] Export(IReadOnlyList<AttendanceExportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var options = new CsvWriterOptions
        {
            // Text fields starting with = @ + - tab or CR (OWASP list) get a leading ' so they are never run as formulas.
            Injection = CsvInjection.Escape,
            WriteByteOrderMark = true,
            FormatProvider = CultureInfo.InvariantCulture,
        };

        using var stream = new MemoryStream();
        using (var csv = CsvWriter.Create(stream, options, leaveOpen: true))
        {
            csv.WriteHeader(ExportColumns.Headers);
            foreach (var row in rows)
            {
                csv.WriteField(row.EmployeeNumber);
                csv.WriteField(row.EmployeeName);
                csv.WriteField(row.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                csv.WriteField(row.Day);
                csv.WriteField(row.CheckIn);
                csv.WriteField(row.CheckOut);
                csv.WriteField(row.Worked);
                csv.WriteField(row.WorkedMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
                csv.WriteField(row.Status.ToString());
                csv.WriteField(row.MissingCheckOut ? "Yes" : "No");
                csv.EndRecord();
            }
        }

        return stream.ToArray();
    }
}

/// <summary>
/// Formatted XLSX (PLAN §7.5): bold header, frozen first row, auto-filter, fixed column widths (no font measuring, which needs
/// system fonts that slim containers lack) and late rows tinted. Text cells are stored as text, never as formulas.
/// </summary>
internal sealed class XlsxAttendanceExporter : IAttendanceExporter
{
    private static readonly double[] ColumnWidths = [14, 28, 12, 12, 10, 10, 14, 15, 10, 18];

    public ExportFormat Format => ExportFormat.Xlsx;

    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public string FileExtension => "xlsx";

    public byte[] Export(IReadOnlyList<AttendanceExportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Attendance");
        var columns = ExportColumns.Headers.Length;

        for (var column = 0; column < columns; column++)
        {
            sheet.Cell(1, column + 1).Value = ExportColumns.Headers[column];
            sheet.Column(column + 1).Width = ColumnWidths[column];
        }

        var header = sheet.Range(1, 1, 1, columns);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#052D49");

        var line = 2;
        foreach (var row in rows)
        {
            sheet.Cell(line, 1).Value = row.EmployeeNumber;
            sheet.Cell(line, 2).Value = row.EmployeeName;
            sheet.Cell(line, 3).Value = row.Date.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(line, 3).Style.DateFormat.Format = "yyyy-mm-dd";
            sheet.Cell(line, 4).Value = row.Day;
            sheet.Cell(line, 5).Value = row.CheckIn;
            sheet.Cell(line, 6).Value = row.CheckOut;
            sheet.Cell(line, 7).Value = row.Worked;
            if (row.WorkedMinutes is { } minutes)
            {
                sheet.Cell(line, 8).Value = minutes;
            }

            sheet.Cell(line, 9).Value = row.Status.ToString();
            sheet.Cell(line, 10).Value = row.MissingCheckOut ? "Yes" : "No";

            if (row.Status == AttendanceStatus.Late)
            {
                sheet.Range(line, 1, line, columns).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF4E5");
            }

            line++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, Math.Max(1, line - 1), columns).SetAutoFilter();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
