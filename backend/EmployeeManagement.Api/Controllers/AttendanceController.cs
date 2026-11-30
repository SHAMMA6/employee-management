using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EmployeeManagement.Api.Controllers;

/// <summary>
/// Check-in/check-out for the signed-in employee (time and employee ID come from the server and the token, never from the
/// request), plus the admin attendance views, export and corrections.
/// </summary>
[Route("api/attendance")]
public sealed class AttendanceController(
    AttendanceService attendance,
    IAttendanceQueries queries,
    AttendanceExportService exports) : ApiControllerBase
{
    /// <summary>Checks in now (server time, business time zone). Allowed 07:30–09:00 inclusive; after 08:30 counts as late.</summary>
    /// <remarks>
    /// Errors use the exact spec messages: 403 "Your account is inactive. Please contact the administrator.",
    /// 422 "Check-in is allowed only between 7:30 AM and 9:00 AM.", 409 "You have already checked in today."
    /// </remarks>
    [HttpPost("check-in")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeSelfService)]
    [EnableRateLimiting(RateLimitPolicies.Attendance)]
    [ProducesResponseType<AttendanceActionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AttendanceActionResponse>> CheckIn(CancellationToken cancellationToken)
    {
        var result = await attendance.CheckInAsync(cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : Problem(result.Error!);
    }

    /// <summary>Checks out now; once per day, on the same business date as the check-in.</summary>
    [HttpPost("check-out")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeSelfService)]
    [EnableRateLimiting(RateLimitPolicies.Attendance)]
    [ProducesResponseType<AttendanceActionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AttendanceActionResponse>> CheckOut(CancellationToken cancellationToken) =>
        FromResult(await attendance.CheckOutAsync(cancellationToken));

    /// <summary>Today's board: every active employee with today's status (Present, Late, NotCheckedIn, Absent or Off).</summary>
    [HttpGet("today")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<PagedResult<DailyAttendanceRow>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DailyAttendanceRow>>> Today([FromQuery] DailyAttendanceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Ok(await queries.GetDailyBoardAsync(query with { Date = null }, cancellationToken));
    }

    /// <summary>The board for any past or current date.</summary>
    [HttpGet("daily")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<PagedResult<DailyAttendanceRow>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<DailyAttendanceRow>>> Daily([FromQuery] DailyAttendanceQuery query, CancellationToken cancellationToken) =>
        Ok(await queries.GetDailyBoardAsync(query, cancellationToken));

    /// <summary>Attendance history with filters, a whitelisted sort and paging.</summary>
    [HttpGet("history")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<PagedResult<AttendanceRecordView>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<AttendanceRecordView>>> History([FromQuery] AttendanceHistoryQuery query, CancellationToken cancellationToken) =>
        Ok(await queries.GetHistoryAsync(query, cancellationToken));

    /// <summary>Per-employee totals for a week (default: this week).</summary>
    [HttpGet("weekly-summary")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<PagedResult<EmployeeWeeklySummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<EmployeeWeeklySummary>>> WeeklySummary([FromQuery] WeeklySummaryQuery query, CancellationToken cancellationToken) =>
        Ok(await queries.GetWeeklySummariesAsync(query, cancellationToken));

    /// <summary>Exports the filtered history as CSV (UTF-8 with BOM, formula-injection safe) or a formatted XLSX.</summary>
    /// <remarks>Requires <c>from</c> and <c>to</c>; at most one year and 50,000 rows.</remarks>
    [HttpGet("export")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [Produces("text/csv", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export([FromQuery] AttendanceExportQuery query, CancellationToken cancellationToken)
    {
        var result = await exports.ExportAsync(query, cancellationToken);
        if (result.IsFailure)
        {
            return Problem(result.Error!);
        }

        Response.Headers.CacheControl = "no-store";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>Corrects a record's times on its own date; recomputes minutes and status and writes an audit entry.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<AttendanceRecordView>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AttendanceRecordView>> Correct(Guid id, CorrectAttendanceRequest request, CancellationToken cancellationToken) =>
        FromResult(await attendance.CorrectAsync(id, request, cancellationToken));
}
