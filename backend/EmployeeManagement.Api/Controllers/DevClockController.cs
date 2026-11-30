using System.Globalization;
using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Infrastructure.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagement.Api.Controllers;

/// <summary>
/// Demo clock: sets the server's business time so the 07:30–09:00 check-in window can be shown at any hour.
/// Exists only when <c>DemoClock:Enabled</c> is true (Development/Demo); Production refuses to start with it (PLAN D-23).
/// </summary>
[Route("api/dev/clock")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class DevClockController(AdjustableTimeProvider demoClock, IBusinessClock businessClock) : ApiControllerBase
{
    private static readonly string[] TimeFormats = ["HH:mm", "HH:mm:ss"];

    /// <summary>Current business time and whether it is simulated.</summary>
    [HttpGet]
    [ProducesResponseType<DemoClockResponse>(StatusCodes.Status200OK)]
    public ActionResult<DemoClockResponse> Get() => State();

    /// <summary>Simulates a business-local time (and optionally a date). Time keeps running from there.</summary>
    [HttpPut]
    [ProducesResponseType<DemoClockResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<DemoClockResponse> Set(SetDemoClockRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TimeOnly.TryParseExact(request.Time, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return Problem(Error.Validation(
                ErrorCodes.ValidationFailed,
                ErrorCodes.ValidationFailedMessage,
                new Dictionary<string, string[]> { ["time"] = ["Time must use the HH:mm format, e.g. 08:00."] }));
        }

        var date = request.Date ?? businessClock.Now().Date;
        demoClock.SetUtcNow(new DateTimeOffset(businessClock.ToUtc(date, time), TimeSpan.Zero));
        return State();
    }

    /// <summary>Returns to real time.</summary>
    [HttpDelete]
    [ProducesResponseType<DemoClockResponse>(StatusCodes.Status200OK)]
    public ActionResult<DemoClockResponse> Reset()
    {
        demoClock.Reset();
        return State();
    }

    private DemoClockResponse State() =>
        new(
            businessClock.Now().Local.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
            demoClock.IsAdjusted,
            businessClock.TimeZone.Id);
}

/// <summary>Business-local time to simulate.</summary>
/// <param name="Time">Local time, <c>HH:mm</c> or <c>HH:mm:ss</c>, e.g. <c>08:00</c>.</param>
/// <param name="Date">Local date (<c>yyyy-MM-dd</c>); today when omitted.</param>
public sealed record SetDemoClockRequest(string Time, DateOnly? Date);

/// <summary>Demo clock state.</summary>
/// <param name="SimulatedLocalTime">Current business-local time, <c>yyyy-MM-ddTHH:mm:ss</c>.</param>
/// <param name="IsActive">True while time is simulated.</param>
/// <param name="TimeZoneId">Business time zone, e.g. <c>Asia/Dubai</c>.</param>
public sealed record DemoClockResponse(string SimulatedLocalTime, bool IsActive, string TimeZoneId);
