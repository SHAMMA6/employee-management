namespace EmployeeManagement.Application.Auth;

/// <summary>Login with a user name (employee number, or <c>admin</c>) or an email address (PLAN D-08).</summary>
/// <param name="UserNameOrEmail">Employee number such as <c>EMP-00002</c>, <c>admin</c>, or the account email.</param>
/// <param name="Password">The account password.</param>
public sealed record LoginRequest(string UserNameOrEmail, string Password);

/// <summary>Change the signed-in user's password. Required before anything else when a temporary password was issued.</summary>
/// <param name="CurrentPassword">The current (or temporary) password.</param>
/// <param name="NewPassword">At least 8 characters with upper case, lower case, a digit and a symbol.</param>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>
/// A signed-in session. The short-lived access token is returned in the body and kept in memory by the browser; the
/// refresh token travels only in an HttpOnly cookie (PLAN D-20).
/// </summary>
/// <param name="AccessToken">JWT to send as <c>Authorization: Bearer …</c>. Valid for 15 minutes.</param>
/// <param name="AccessTokenExpiresAtUtc">When the access token expires (UTC).</param>
/// <param name="User">The signed-in user.</param>
public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAtUtc, CurrentUserResponse User);

/// <summary>The signed-in user.</summary>
/// <param name="UserId">Account ID.</param>
/// <param name="UserName">Employee number, or <c>admin</c>.</param>
/// <param name="Email">Account email.</param>
/// <param name="DisplayName">Employee full name, or the user name when there is no profile.</param>
/// <param name="Roles"><c>Admin</c> and/or <c>Employee</c>.</param>
/// <param name="EmployeeId">Linked employee profile, if any.</param>
/// <param name="MustChangePassword">True while a temporary password is in use; only auth endpoints work until it is changed.</param>
public sealed record CurrentUserResponse(
    Guid UserId,
    string UserName,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    Guid? EmployeeId,
    bool MustChangePassword);

/// <summary>Service-level result of a sign-in: the response body plus the refresh token for the cookie.</summary>
public sealed record AuthSession(AuthResponse Response, string RefreshToken, DateTime RefreshTokenExpiresAtUtc);
