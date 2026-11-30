namespace EmployeeManagement.Application.Common;

/// <summary>Platform-wide error codes and messages (PLAN §6.4). Feature codes live next to each feature.</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation.failed";
    public const string ValidationFailedMessage = "One or more validation errors occurred.";

    public const string Unauthenticated = "auth.unauthenticated";
    public const string UnauthenticatedMessage = "Authentication is required to access this resource.";

    public const string Forbidden = "auth.forbidden";
    public const string ForbiddenMessage = "You do not have permission to perform this action.";

    public const string NotFound = "not_found";
    public const string NotFoundMessage = "The requested resource was not found.";

    public const string Conflict = "conflict";
    public const string ConflictMessage = "The request conflicts with existing data.";

    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string ConcurrencyConflictMessage = "The data was changed by someone else. Reload and try again.";

    public const string RateLimited = "rate_limited";
    public const string RateLimitedMessage = "Too many requests. Please wait and try again.";

    public const string ServerError = "server_error";
    public const string ServerErrorMessage = "An unexpected error occurred.";
}
