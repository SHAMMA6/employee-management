using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Signatures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagement.Api.Controllers;

/// <summary>
/// Employee self-service. The employee ID always comes from the token's <c>employee_id</c> claim, never from the route or
/// body, so one employee can never reach another's data (spec §6, PLAN §8 IDOR).
/// </summary>
[Route("api/me")]
[Authorize(Policy = AuthorizationPolicies.EmployeeSelfService)]
public sealed class MeController(
    EmployeeService employees,
    SignatureService signatures,
    IAttendanceQueries attendance,
    ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>The signed-in employee's profile (read-only; National ID masked).</summary>
    [HttpGet("profile")]
    [ProducesResponseType<MyProfile>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MyProfile>> Profile(CancellationToken cancellationToken) =>
        FromResult(await employees.GetMyProfileAsync(cancellationToken));

    /// <summary>Everything the check-in card needs: server time, window, state and today's record.</summary>
    [HttpGet("attendance/today")]
    [ProducesResponseType<TodayAttendance>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TodayAttendance>> Today(CancellationToken cancellationToken) =>
        CurrentEmployeeId is { } employeeId
            ? Ok(await attendance.GetTodayAsync(employeeId, cancellationToken))
            : Problem(AttendanceErrors.ProfileMissing);

    /// <summary>The signed-in employee's attendance history, newest first.</summary>
    [HttpGet("attendance")]
    [ProducesResponseType<PagedResult<AttendanceRecordView>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<AttendanceRecordView>>> History([FromQuery] MyAttendanceQuery query, CancellationToken cancellationToken) =>
        CurrentEmployeeId is { } employeeId
            ? Ok(await attendance.GetMyAttendanceAsync(employeeId, query, cancellationToken))
            : Problem(AttendanceErrors.ProfileMissing);

    /// <summary>The signed-in employee's week (default this week) with a status per day and totals.</summary>
    /// <param name="weekStart">Any date in the wanted week (<c>yyyy-MM-dd</c>).</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    [HttpGet("attendance/weekly-summary")]
    [ProducesResponseType<WeeklySummary>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WeeklySummary>> WeeklySummary([FromQuery] DateOnly? weekStart, CancellationToken cancellationToken) =>
        CurrentEmployeeId is { } employeeId
            ? Ok(await attendance.GetWeeklySummaryAsync(employeeId, weekStart, cancellationToken))
            : Problem(AttendanceErrors.ProfileMissing);

    /// <summary>Only from the token: these endpoints never accept an employee ID from the request.</summary>
    private Guid? CurrentEmployeeId => currentUser.EmployeeId;

    /// <summary>The signed-in employee's signature as PNG (never cached).</summary>
    [HttpGet("signature")]
    [Produces("image/png")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSignature(CancellationToken cancellationToken)
    {
        var result = await signatures.GetForCurrentUserAsync(cancellationToken);
        if (result.IsFailure)
        {
            return Problem(result.Error!);
        }

        Response.Headers.CacheControl = "no-store";
        return File(result.Value, "image/png");
    }

    /// <summary>
    /// Uploads a signature (a file, or a PNG drawn on the canvas). Allowed only while none is on file; otherwise 409
    /// "A signature is already on file. Contact the administrator to change it."
    /// </summary>
    [HttpPost("signature")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SignatureForm.RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = SignatureForm.RequestLimitBytes)]
    [ProducesResponseType<SignatureInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<SignatureInfo>> UploadSignature([FromForm] SignatureForm form, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (form.ToUpload() is not { } upload)
        {
            return Problem(SignatureErrors.InvalidFile);
        }

        await using (upload.Content)
        {
            Result<SignatureInfo> result = await signatures.UploadForCurrentUserAsync(upload, cancellationToken);
            return FromResult(result);
        }
    }
}
