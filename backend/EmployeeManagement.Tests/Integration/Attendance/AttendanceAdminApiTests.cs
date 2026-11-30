using System.Net;
using System.Net.Http.Json;
using System.Text;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Audit;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Dashboard;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Attendance;

/// <summary>Admin attendance views, corrections, export, dashboard and audit log through the real API.</summary>
public sealed class AttendanceAdminApiTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static readonly DateOnly Monday = new(2026, 11, 30);
    private static readonly DateOnly Tuesday = new(2026, 12, 1);
    private static readonly DateOnly Today = new(2026, 12, 2);

    [Fact]
    public async Task Correction_RecomputesMinutesAndStatusAndIsAudited()
    {
        var (client, admin) = await SignInAdminAsync();
        var employeeId = await AddEmployeeAsync("Sara", "Ahmed");
        var recordId = await AddRecordAsync(employeeId, Tuesday, new TimeOnly(8, 0), checkOutLocal: null);
        var before = await GetRecordAsync(client, admin, employeeId);

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/attendance/{recordId}", admin, new
        {
            checkInLocal = "08:40",
            checkOutLocal = "17:10",
            reason = "Forgot to check out",
            rowVersion = before.RowVersion,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var corrected = (await response.Content.ReadFromJsonAsync<AttendanceRecordView>(Json.Options))!;
        corrected.WorkedMinutes.Should().Be(510);
        corrected.Status.Should().Be(AttendanceStatus.Late, "08:40 is after the 08:30 threshold");
        corrected.IsCorrected.Should().BeTrue();
        corrected.IsCheckOutMissing.Should().BeFalse();

        await using var scope = Fixture.CreateScope();
        var audit = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .SingleAsync(l => l.EntityId == recordId.ToString() && l.Action == AuditAction.AttendanceCorrected);
        audit.OldValues.Should().Contain("\"CheckIn\":\"08:00\"");
        audit.NewValues.Should().Contain("\"CheckIn\":\"08:40\"").And.Contain("Forgot to check out");

        using var stale = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/attendance/{recordId}", admin, new
        {
            checkInLocal = "08:00",
            reason = "Second edit with an old version",
            rowVersion = before.RowVersion,
        });
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Correction_WithCheckOutBeforeCheckIn_Returns400()
    {
        var (client, admin) = await SignInAdminAsync();
        var employeeId = await AddEmployeeAsync("Sara", "Ahmed");
        var recordId = await AddRecordAsync(employeeId, Tuesday, new TimeOnly(8, 0), checkOutLocal: null);
        var before = await GetRecordAsync(client, admin, employeeId);

        using var response = await EmployeesApi.SendAsync(client, HttpMethod.Put, $"/api/attendance/{recordId}", admin, new
        {
            checkInLocal = "09:00",
            checkOutLocal = "08:00",
            reason = "Typo in the times",
            rowVersion = before.RowVersion,
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthApi.ProblemAsync(response)).GetProperty("errors").GetProperty("checkOutLocal")[0].GetString().Should().Be("Check-out must be after check-in.");
    }

    [Fact]
    public async Task DailyBoard_ShowsEveryActiveEmployeeWithTodaysStatus()
    {
        var (client, admin) = await SignInAdminAsync();
        var present = await AddEmployeeAsync("Board", "Present");
        var late = await AddEmployeeAsync("Board", "Late");
        var missing = await AddEmployeeAsync("Board", "Missing");
        await AddRecordAsync(present, Today, new TimeOnly(8, 0), null);
        await AddRecordAsync(late, Today, new TimeOnly(8, 45), null, AttendanceStatus.Late);

        var board = await GetAsync<PagedResult<DailyAttendanceRow>>(client, admin, "/api/attendance/today?search=Board&pageSize=50");
        var lateOnly = await GetAsync<PagedResult<DailyAttendanceRow>>(client, admin, "/api/attendance/today?search=Board&status=Late");
        var notCheckedIn = await GetAsync<PagedResult<DailyAttendanceRow>>(client, admin, "/api/attendance/today?search=Board&status=NotCheckedIn");

        board.Items.Single(r => r.EmployeeId == present).Status.Should().Be(DayStatus.Present);
        board.Items.Single(r => r.EmployeeId == late).Status.Should().Be(DayStatus.Late);
        board.Items.Single(r => r.EmployeeId == missing).Status.Should().Be(DayStatus.NotCheckedIn, "the window is still open at 08:00");
        lateOnly.Items.Should().ContainSingle().Which.EmployeeId.Should().Be(late);
        notCheckedIn.Items.Should().ContainSingle().Which.EmployeeId.Should().Be(missing);

        var yesterday = await GetAsync<PagedResult<DailyAttendanceRow>>(client, admin, $"/api/attendance/daily?date={Tuesday:yyyy-MM-dd}&search=Board");
        yesterday.Items.Should().OnlyContain(r => r.Status == DayStatus.Absent);
    }

    [Fact]
    public async Task History_FiltersSortsAndPagesStably()
    {
        var (client, admin) = await SignInAdminAsync();
        var employeeId = await AddEmployeeAsync("History", "Person");
        await AddRecordAsync(employeeId, Monday, new TimeOnly(8, 0), new TimeOnly(16, 0));
        await AddRecordAsync(employeeId, Tuesday, new TimeOnly(8, 45), new TimeOnly(17, 0), AttendanceStatus.Late);

        var all = await GetAsync<PagedResult<AttendanceRecordView>>(client, admin, $"/api/attendance/history?employeeId={employeeId}");
        var late = await GetAsync<PagedResult<AttendanceRecordView>>(client, admin, $"/api/attendance/history?employeeId={employeeId}&status=Late");
        var byMinutes = await GetAsync<PagedResult<AttendanceRecordView>>(client, admin, $"/api/attendance/history?employeeId={employeeId}&sortBy=workedMinutes&sortDirection=asc");

        all.Items.Select(r => r.AttendanceDate).Should().Equal(Tuesday, Monday);
        late.Items.Should().ContainSingle().Which.Status.Should().Be(AttendanceStatus.Late);
        byMinutes.Items.Select(r => r.WorkedMinutes).Should().Equal(480, 495);

        using var badSort = await AuthApi.GetAsync(client, "/api/attendance/history?sortBy=passwordHash", admin);
        badSort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WeeklySummaryPerEmployee_TotalsTheWeek()
    {
        var (client, admin) = await SignInAdminAsync();
        var employeeId = await AddEmployeeAsync("Weekly", "Person");
        await AddRecordAsync(employeeId, Monday, new TimeOnly(8, 0), new TimeOnly(16, 0));
        await AddRecordAsync(employeeId, Tuesday, new TimeOnly(8, 45), null, AttendanceStatus.Late);

        var page = await GetAsync<PagedResult<EmployeeWeeklySummary>>(client, admin, "/api/attendance/weekly-summary?search=Weekly");

        page.Items.Should().ContainSingle().Which.Should().Be(
            new EmployeeWeeklySummary(employeeId, page.Items[0].EmployeeNumber, "Weekly Person", 480, 2, 1, 1));
    }

    [Fact]
    public async Task ExportCsv_HasTheRightFileTypeNameBomAndInjectionGuard()
    {
        var (client, admin) = await SignInAdminAsync();
        var employeeId = await AddEmployeeAsync("=HYPERLINK(\"http://evil\")", "Payload");
        await AddRecordAsync(employeeId, Tuesday, new TimeOnly(8, 0), new TimeOnly(17, 0));

        using var response = await AuthApi.GetAsync(client, $"/api/attendance/export?format=csv&from={Monday:yyyy-MM-dd}&to={Today:yyyy-MM-dd}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        response.Content.Headers.ContentDisposition!.FileName.Should().Be("attendance_20261130_20261202.csv");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        // The field contains quotes, so it is also quoted (RFC 4180); either way it starts with the ' guard.
        Encoding.UTF8.GetString(bytes).Should().Contain(",\"'=HYPERLINK").And.NotContain(",=HYPERLINK").And.NotContain(",\"=HYPERLINK");
    }

    [Fact]
    public async Task ExportXlsx_ReturnsAnExcelFile()
    {
        var (client, admin) = await SignInAdminAsync();

        using var response = await AuthApi.GetAsync(client, $"/api/attendance/export?format=xlsx&from={Monday:yyyy-MM-dd}&to={Today:yyyy-MM-dd}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        response.Content.Headers.ContentDisposition!.FileName.Should().Be("attendance_20261130_20261202.xlsx");
        (await response.Content.ReadAsByteArrayAsync()).Take(2).Should().Equal((byte)'P', (byte)'K');
    }

    [Theory]
    [InlineData("format=csv")]
    [InlineData("format=csv&from=2025-01-01&to=2026-12-01")]
    [InlineData("format=pdf&from=2026-11-01&to=2026-12-01")]
    public async Task Export_WithoutRangeOrOverAYearOrUnknownFormat_Returns400(string query)
    {
        var (client, admin) = await SignInAdminAsync();

        using var response = await AuthApi.GetAsync(client, $"/api/attendance/export?{query}", admin);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Dashboard_OnAKnownFixture_ReturnsTheExpectedNumbers()
    {
        var (client, admin) = await SignInAdminAsync();
        var a = await AddEmployeeAsync("Dash", "Alpha");
        var b = await AddEmployeeAsync("Dash", "Bravo");
        await AddEmployeeAsync("Dash", "Charlie");
        var inactive = await AddEmployeeAsync("Dash", "Inactive", isActive: false);
        await AddRecordAsync(a, Monday, new TimeOnly(8, 0), new TimeOnly(16, 0));
        await AddRecordAsync(a, Tuesday, new TimeOnly(8, 45), new TimeOnly(16, 15), AttendanceStatus.Late);
        await AddRecordAsync(a, Today, new TimeOnly(7, 45), null);
        await AddRecordAsync(b, Today, new TimeOnly(7, 55), null, AttendanceStatus.Late);
        await AddRecordAsync(b, new DateOnly(2026, 11, 26), new TimeOnly(8, 0), null);
        await AddRecordAsync(inactive, Today, new TimeOnly(8, 0), null);

        var summary = await GetAsync<DashboardSummary>(client, admin, "/api/dashboard/summary");

        summary.TotalActiveEmployees.Should().Be(4, "the seeded admin plus A, B and C");
        summary.CheckedInToday.Should().Be(2);
        summary.NotCheckedInToday.Should().Be(2);
        summary.LateArrivalsToday.Should().Be(1);
        summary.AttendanceRecordsThisWeek.Should().Be(4);
        summary.AverageWeeklyWorkedHours.Should().Be(7.8m);
        summary.MissingCheckOutsLast7Days.Should().Be(1);
        summary.Trend.Should().HaveCount(6);
        summary.Trend[^1].Should().Be(new DashboardTrendPoint(Monday, 4, 2, 15.5m));
    }

    [Fact]
    public async Task AuditLogs_AreAdminOnlyAndShowMaskedFieldChanges()
    {
        var (client, admin) = await SignInAdminAsync();
        var created = await EmployeesApi.CreateAsync(client, admin, EmployeesApi.NewEmployee(nationalId: "784-1990-4444444-4"));
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        var employeeToken = (await AuthApi.SignInAsync(client, account.UserName, account.Password)).AccessToken;

        using var forbidden = await AuthApi.GetAsync(client, "/api/audit-logs", employeeToken);
        var page = await GetAsync<PagedResult<AuditLogItem>>(client, admin, $"/api/audit-logs?search={created.Employee.Id}&action=Created");

        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var entry = page.Items.Should().ContainSingle().Subject;
        entry.EntityName.Should().Be("Employee");
        entry.UserName.Should().Be("admin");
        entry.Changes.Single(c => c.Field == "NationalId").NewValue.Should().Be("••••••••4444");
        entry.Changes.Should().NotContain(c => c.NewValue == "784199044444444");
    }

    [Theory]
    [InlineData("/api/attendance/today")]
    [InlineData("/api/attendance/history")]
    [InlineData("/api/attendance/weekly-summary")]
    [InlineData("/api/attendance/export?format=csv&from=2026-11-01&to=2026-12-01")]
    [InlineData("/api/dashboard/summary")]
    public async Task AdminAttendanceRoutes_AsEmployee_Return403(string path)
    {
        using var client = Fixture.Api.CreateApiClient();
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        var token = (await AuthApi.SignInAsync(client, account.UserName, account.Password)).AccessToken;

        using var response = await AuthApi.GetAsync(client, path, token);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<(HttpClient Client, string Token)> SignInAdminAsync()
    {
        var client = Fixture.Api.CreateApiClient();
        return (client, (await AuthApi.SignInAsAdminAsync(client)).AccessToken);
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string token, string path)
    {
        using var response = await AuthApi.GetAsync(client, path, token);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private static async Task<AttendanceRecordView> GetRecordAsync(HttpClient client, string token, Guid employeeId) =>
        (await GetAsync<PagedResult<AttendanceRecordView>>(client, token, $"/api/attendance/history?employeeId={employeeId}")).Items.Single();

    private async Task<Guid> AddEmployeeAsync(string firstName, string lastName, bool isActive = true)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var employee = Employee.Create(firstName, lastName, "+971501234567", TestData.UniqueNationalId(), new DateOnly(1990, 1, 15), isActive);
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee.Id;
    }

    private async Task<Guid> AddRecordAsync(
        Guid employeeId,
        DateOnly date,
        TimeOnly checkInLocal,
        TimeOnly? checkOutLocal,
        AttendanceStatus status = AttendanceStatus.Present)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var record = AttendanceRecord.CheckIn(employeeId, date, ToUtc(date, checkInLocal), status);
        if (checkOutLocal is { } checkOut)
        {
            record.CheckOut(ToUtc(date, checkOut));
        }

        db.AttendanceRecords.Add(record);
        await db.SaveChangesAsync();
        return record.Id;
    }

    /// <summary>Dubai is UTC+4.</summary>
    private static DateTime ToUtc(DateOnly date, TimeOnly local) => new DateTime(date, local, DateTimeKind.Utc).AddHours(-4);
}
