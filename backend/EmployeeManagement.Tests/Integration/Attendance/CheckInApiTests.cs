using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Attendance;

/// <summary>Spec §12 check-in acceptance scenarios through the real API (PLAN §10.2–10.3). Fixture time: Wed 08:00 Dubai.</summary>
public sealed class CheckInApiTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task CheckIn_At0800_Returns201Present_ThenAgainReturns409WithTheExactText()
    {
        var (client, token, _) = await SignInEmployeeAsync();

        using var first = await Post(client, "/api/attendance/check-in", token);
        using var second = await Post(client, "/api/attendance/check-in", token);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = (await first.Content.ReadFromJsonAsync<AttendanceActionResponse>(Json.Options))!;
        body.Message.Should().Be("Checked in successfully at 8:00 AM.");
        body.Record.Status.Should().Be(AttendanceStatus.Present);
        body.Record.CheckInLocal.Should().Be("08:00");
        body.Record.AttendanceDate.Should().Be(new DateOnly(2026, 12, 2));

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await AuthApi.ProblemAsync(second);
        problem.GetProperty("code").GetString().Should().Be("attendance.already_checked_in");
        problem.GetProperty("detail").GetString().Should().Be("You have already checked in today.");
    }

    [Fact]
    public async Task CheckIn_At0915_Returns422WithTheExactText()
    {
        SetLocalTime(9, 15); // before signing in: access tokens live 15 minutes on the same clock
        var (client, token, _) = await SignInEmployeeAsync();

        using var response = await Post(client, "/api/attendance/check-in", token);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await AuthApi.ProblemAsync(response)).GetProperty("detail").GetString().Should().Be("Check-in is allowed only between 7:30 AM and 9:00 AM.");
    }

    [Fact]
    public async Task CheckIn_At0845_IsMarkedLate()
    {
        SetLocalTime(8, 45);
        var (client, token, _) = await SignInEmployeeAsync();

        using var response = await Post(client, "/api/attendance/check-in", token);

        var body = (await response.Content.ReadFromJsonAsync<AttendanceActionResponse>(Json.Options))!;
        body.Record.Status.Should().Be(AttendanceStatus.Late);
        body.Message.Should().Be("Checked in successfully at 8:45 AM. You are marked late.");
    }

    [Fact]
    public async Task CheckIn_WhenTheEmployeeIsInactive_Returns403WithTheExactText()
    {
        var (client, token, account) = await SignInEmployeeAsync();
        using (var warmUp = await AuthApi.GetAsync(client, "/api/me/attendance/today", token))
        {
            warmUp.StatusCode.Should().Be(HttpStatusCode.OK); // caches "active" for this user for 60 seconds
        }

        await using (var scope = Fixture.CreateScope())
        {
            // Deactivated after sign-in, inside the 60-second token cache: the check-in rule itself must refuse.
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Employees
                .Where(e => e.Id == account.EmployeeId).ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false));
        }

        using var response = await Post(client, "/api/attendance/check-in", token);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemAsync(response)).GetProperty("detail").GetString().Should().Be("Your account is inactive. Please contact the administrator.");
    }

    [Fact]
    public async Task CheckIn_AfterDeactivation_Returns401WithTheExactInactiveText()
    {
        var (client, token, account) = await SignInEmployeeAsync();
        using (var warmUp = await AuthApi.GetAsync(client, "/api/me/attendance/today", token))
        {
            warmUp.StatusCode.Should().Be(HttpStatusCode.OK); // caches "active" for this user for 60 seconds
        }

        // Deactivated through the admin API, which also drops the cached status: the old access token stops working at once.
        var admin = await AuthApi.SignInAsAdminAsync(client);
        using (var deactivate = await EmployeesApi.SendAsync(client, HttpMethod.Patch, $"/api/employees/{account.EmployeeId}/status", admin.AccessToken, new { isActive = false }))
        {
            deactivate.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var response = await Post(client, "/api/attendance/check-in", token);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("account.inactive");
        problem.GetProperty("detail").GetString().Should().Be("Your account is inactive. Please contact the administrator.");
        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AttendanceRecords.AnyAsync(a => a.EmployeeId == account.EmployeeId))
            .Should().BeFalse();
    }

    [Fact]
    public async Task ConcurrentCheckIns_20AtOnce_GiveExactlyOne201And19Conflicts()
    {
        var (client, token, account) = await SignInEmployeeAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Post(client, "/api/attendance/check-in", token)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(19);
        foreach (var response in responses)
        {
            response.Dispose();
        }

        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().AttendanceRecords.CountAsync(a => a.EmployeeId == account.EmployeeId))
            .Should().Be(1);
    }

    [Fact]
    public async Task CheckOut_AfterCheckIn_ComputesWorkedMinutes_ThenRefusesASecondCheckOut()
    {
        var (client, morningToken, account) = await SignInEmployeeAsync();
        using (var checkIn = await Post(client, "/api/attendance/check-in", morningToken))
        {
            checkIn.EnsureSuccessStatusCode();
        }

        Fixture.Clock.Advance(TimeSpan.FromHours(9) + TimeSpan.FromMinutes(4));
        var token = (await AuthApi.SignInAsync(client, account.UserName, account.Password)).AccessToken; // the morning token expired
        using var checkOut = await Post(client, "/api/attendance/check-out", token);
        using var again = await Post(client, "/api/attendance/check-out", token);

        checkOut.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await checkOut.Content.ReadFromJsonAsync<AttendanceActionResponse>(Json.Options))!;
        body.Record.WorkedMinutes.Should().Be(544);
        body.Record.CheckOutLocal.Should().Be("17:04");
        body.Message.Should().Be("Checked out at 5:04 PM. You worked 9h 4m today.");
        (await AuthApi.ProblemAsync(again)).GetProperty("detail").GetString().Should().Be("You have already checked out today.");
    }

    [Fact]
    public async Task CheckOut_WithoutCheckIn_Returns409NotCheckedIn()
    {
        var (client, token, _) = await SignInEmployeeAsync();

        using var response = await Post(client, "/api/attendance/check-out", token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await AuthApi.ProblemAsync(response)).GetProperty("detail").GetString().Should().Be("You have not checked in today.");
    }

    [Fact]
    public async Task Today_ReportsServerTimeWindowStateAndTheRecord()
    {
        var (client, token, _) = await SignInEmployeeAsync();
        using (await Post(client, "/api/attendance/check-in", token))
        {
        }

        using var response = await AuthApi.GetAsync(client, "/api/me/attendance/today", token);

        var today = (await response.Content.ReadFromJsonAsync<TodayAttendance>(Json.Options))!;
        today.BusinessDate.Should().Be(new DateOnly(2026, 12, 2));
        today.ServerTimeLocal.Should().Be("2026-12-02T08:00:00");
        today.TimeZoneId.Should().Be("Asia/Dubai");
        (today.CheckInWindowStart, today.CheckInWindowEnd, today.LateAfter).Should().Be(("07:30", "09:00", "08:30"));
        today.WindowState.Should().Be(WindowState.Open);
        today.Record!.Status.Should().Be(AttendanceStatus.Present);
        today.IsDemoClock.Should().BeFalse();
    }

    [Fact]
    public async Task MeEndpoints_IgnoreAnyEmployeeIdInTheRequest()
    {
        var (client, token, me) = await SignInEmployeeAsync();
        var other = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        await AddRecordAsync(other.EmployeeId, new DateOnly(2026, 12, 1));
        using (await Post(client, "/api/attendance/check-in", token))
        {
        }

        using var history = await AuthApi.GetAsync(client, $"/api/me/attendance?employeeId={other.EmployeeId}", token);
        using var week = await AuthApi.GetAsync(client, $"/api/me/attendance/weekly-summary?employeeId={other.EmployeeId}", token);

        var records = (await history.Content.ReadFromJsonAsync<PagedResult<AttendanceRecordView>>(Json.Options))!;
        records.Items.Should().NotBeEmpty().And.OnlyContain(r => r.EmployeeId == me.EmployeeId);
        var summary = (await week.Content.ReadFromJsonAsync<WeeklySummary>(Json.Options))!;
        summary.Days.Single(d => d.Date == new DateOnly(2026, 12, 1)).Status.Should().Be(DayStatus.Absent, "the other employee's record is not visible");
    }

    [Fact]
    public async Task WeeklySummary_ShowsAStatusPerDayAndTotals()
    {
        var (client, token, me) = await SignInEmployeeAsync();
        await AddRecordAsync(me.EmployeeId, new DateOnly(2026, 11, 30), workedMinutes: 480);

        using var response = await AuthApi.GetAsync(client, "/api/me/attendance/weekly-summary", token);

        var summary = (await response.Content.ReadFromJsonAsync<WeeklySummary>(Json.Options))!;
        summary.WeekStart.Should().Be(new DateOnly(2026, 11, 30));
        summary.TotalWorkedMinutes.Should().Be(480);
        summary.Days.Select(d => d.Status).Should().Equal(
            DayStatus.Present, DayStatus.Absent, DayStatus.NotCheckedIn, DayStatus.Upcoming, DayStatus.Upcoming, DayStatus.Upcoming, DayStatus.Upcoming);
    }

    private async Task<(HttpClient Client, string Token, TestAccount Account)> SignInEmployeeAsync()
    {
        var client = Fixture.Api.CreateApiClient();
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        var token = (await AuthApi.SignInAsync(client, account.UserName, account.Password)).AccessToken;
        return (client, token, account);
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, string token) =>
        EmployeesApi.SendAsync(client, HttpMethod.Post, path, token);

    private void SetLocalTime(int hour, int minute) =>
        Fixture.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 2, hour, minute, 0, TimeSpan.FromHours(4)));

    private async Task AddRecordAsync(Guid employeeId, DateOnly date, int? workedMinutes = null)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var checkIn = new DateTime(date, new TimeOnly(4, 0), DateTimeKind.Utc);
        var record = AttendanceRecord.CheckIn(employeeId, date, checkIn, AttendanceStatus.Present);
        if (workedMinutes is { } minutes)
        {
            record.CheckOut(checkIn.AddMinutes(minutes));
        }

        db.AttendanceRecords.Add(record);
        await db.SaveChangesAsync();
    }
}
