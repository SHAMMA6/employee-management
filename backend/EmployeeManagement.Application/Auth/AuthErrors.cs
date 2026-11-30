using EmployeeManagement.Application.Common;

namespace EmployeeManagement.Application.Auth;

/// <summary>Authentication errors with their exact user-facing messages (PLAN §6.4).</summary>
public static class AuthErrors
{
    /// <summary>Exact spec message. Used by login, check-in and check-out.</summary>
    public const string AccountInactiveMessage = "Your account is inactive. Please contact the administrator.";

    public const string PasswordChangeRequiredCode = "auth.password_change_required";
    public const string PasswordChangeRequiredMessage = "You must change your password before continuing.";

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "Invalid username or password.");

    public static readonly Error LockedOut =
        Error.Unauthorized("auth.locked_out", "Too many failed attempts. Try again in 15 minutes.");

    public static readonly Error AccountInactive = Error.Forbidden("account.inactive", AccountInactiveMessage);

    public static readonly Error RefreshInvalid =
        Error.Unauthorized("auth.refresh_invalid", "Your session has expired. Please sign in again.");

    public static readonly Error NotAuthenticated =
        Error.Unauthorized(ErrorCodes.Unauthenticated, ErrorCodes.UnauthenticatedMessage);

    public const string CurrentPasswordIncorrectMessage = "Current password is incorrect.";
}
