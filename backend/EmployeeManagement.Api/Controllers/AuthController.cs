using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Auth;
using EmployeeManagement.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EmployeeManagement.Api.Controllers;

/// <summary>
/// Sign-in and session management. The access token is returned in the body; the refresh token is set only as an
/// HttpOnly, Secure, SameSite=Strict cookie scoped to <c>/api/auth</c> (PLAN D-20).
/// </summary>
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>Signs in with a user name (employee number, or <c>admin</c>) or an email address.</summary>
    /// <remarks>
    /// Rate-limited to 5 attempts per minute per IP. Five wrong passwords lock the account for 15 minutes.
    /// An inactive account gets 403 with "Your account is inactive. Please contact the administrator."
    /// </remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        SessionResponse(await authService.LoginAsync(request, cancellationToken));

    /// <summary>Exchanges the refresh cookie for a new access token and a new (rotated) refresh cookie.</summary>
    /// <remarks>Reusing an already-rotated refresh token revokes every token of that session (reuse detection).</remarks>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> RefreshToken(CancellationToken cancellationToken) =>
        SessionResponse(await authService.RefreshAsync(RefreshTokenCookie.Read(Request), cancellationToken));

    /// <summary>Ends the session: revokes the refresh-token family and clears the cookie.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Clear(Response);
        return NoContent();
    }

    /// <summary>Changes the password and starts a new session; other sessions of the user are signed out.</summary>
    /// <remarks>Allowed while a temporary password is pending (the only endpoints that are, with <c>me</c>).</remarks>
    [HttpPost("change-password")]
    [Authorize(Policy = AuthorizationPolicies.AllowPasswordChange)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        SessionResponse(await authService.ChangePasswordAsync(request, cancellationToken));

    /// <summary>The signed-in user (restores the session after a page reload, together with refresh-token).</summary>
    [HttpGet("me")]
    [Authorize(Policy = AuthorizationPolicies.AllowPasswordChange)]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken) =>
        FromResult(await authService.GetCurrentUserAsync(cancellationToken));

    private ActionResult<AuthResponse> SessionResponse(Result<AuthSession> result)
    {
        if (result.IsFailure)
        {
            if (result.Error!.Type == ErrorType.Unauthorized)
            {
                RefreshTokenCookie.Clear(Response);
            }

            return Problem(result.Error);
        }

        var session = result.Value;
        RefreshTokenCookie.Append(Response, session.RefreshToken, session.RefreshTokenExpiresAtUtc);
        return Ok(session.Response);
    }
}
