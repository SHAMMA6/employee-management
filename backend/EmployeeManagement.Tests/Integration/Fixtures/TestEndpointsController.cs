using EmployeeManagement.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>
/// Test-only endpoints (added to the API by <see cref="ApiFactory"/>) to exercise the platform before feature endpoints
/// exist: the fallback policy, AdminOnly, EmployeeSelfService and the unhandled-exception path.
/// </summary>
[ApiController]
[Route("api/test")]
public sealed class TestEndpointsController : ControllerBase
{
    public const string SecretDetail = "secret internal detail C:\\inetpub\\connection=Server";

    [HttpGet("protected")]
    public IActionResult Protected() => Ok(new { ok = true });

    [HttpGet("admin")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public IActionResult AdminOnly() => Ok(new { ok = true });

    [HttpGet("self-service")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeSelfService)]
    public IActionResult SelfService() => Ok(new { ok = true });

    [HttpGet("boom")]
    [AllowAnonymous]
    public IActionResult Boom() => throw new InvalidOperationException(SecretDetail);
}
