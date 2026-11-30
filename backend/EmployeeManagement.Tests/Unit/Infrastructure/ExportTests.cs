using System.Text;
using ClosedXML.Excel;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Infrastructure.Export;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Infrastructure;

/// <summary>PLAN §7.5 export formats, including the CSV formula-injection guard.</summary>
public sealed class ExportTests
{
    private static readonly AttendanceExportRow[] Rows =
    [
        new("EMP-00002", "أحمد المنصوري", new DateOnly(2026, 12, 1), "Tuesday", "08:02", "17:01", "8:59", 539, AttendanceStatus.Present, false),
        new("EMP-00003", "=HYPERLINK(\"http://evil\",\"x\")", new DateOnly(2026, 12, 1), "Tuesday", "08:45", "", "", null, AttendanceStatus.Late, true),
        new("EMP-00004", "+SUM(A1)", new DateOnly(2026, 12, 1), "Tuesday", "08:10", "", "", null, AttendanceStatus.Present, true),
        new("EMP-00005", "@cmd", new DateOnly(2026, 12, 1), "Tuesday", "08:10", "", "", null, AttendanceStatus.Present, true),
    ];

    [Fact]
    public void Csv_StartsWithUtf8BomAndKeepsArabicNames()
    {
        var bytes = new CsvAttendanceExporter().Export(Rows);

        bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        var text = Encoding.UTF8.GetString(bytes);
        text.Should().Contain("Employee No,Employee Name,Date,Day,Check-in,Check-out,Worked (h:mm),Worked minutes,Status,Missing check-out");
        text.Should().Contain("EMP-00002,أحمد المنصوري,2026-12-01,Tuesday,08:02,17:01,8:59,539,Present,No");
    }

    [Fact]
    public void Csv_PrefixesFormulaLikeCellsSoSpreadsheetsTreatThemAsText()
    {
        var text = Encoding.UTF8.GetString(new CsvAttendanceExporter().Export(Rows));

        text.Should().Contain("'=HYPERLINK").And.Contain("'+SUM(A1)").And.Contain("'@cmd");
        text.Split("\r\n").Should().NotContain(line => line.Contains(",=", StringComparison.Ordinal) || line.Contains(",+", StringComparison.Ordinal));
    }

    [Fact]
    public void Xlsx_HasBoldFrozenFilteredHeaderAndTintedLateRows()
    {
        var bytes = new XlsxAttendanceExporter().Export(Rows);

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var sheet = workbook.Worksheet("Attendance");
        sheet.Cell(1, 1).GetString().Should().Be("Employee No");
        sheet.Cell(1, 1).Style.Font.Bold.Should().BeTrue();
        sheet.SheetView.SplitRow.Should().Be(1);
        sheet.AutoFilter.IsEnabled.Should().BeTrue();
        sheet.Cell(2, 2).GetString().Should().Be("أحمد المنصوري");
        sheet.Cell(2, 8).GetValue<int>().Should().Be(539);
        sheet.Cell(3, 2).HasFormula.Should().BeFalse("names are stored as text, never as formulas");
        sheet.Cell(3, 1).Style.Fill.BackgroundColor.Should().Be(XLColor.FromHtml("#FFF4E5"));
    }
}
