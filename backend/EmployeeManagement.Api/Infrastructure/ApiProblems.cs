using System.Diagnostics;
using EmployeeManagement.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// One shape for every error response (PLAN D-19, §6.5): RFC 9457 ProblemDetails plus <c>code</c> and <c>traceId</c>.
/// Used by controllers, the exception handler, authentication events and the rate limiter.
/// </summary>
public static class ApiProblems
{
    public const string ContentType = "application/problem+json";

    /// <summary>Fills the standard fields a problem may be missing.</summary>
    public static void Enrich(ProblemDetails problem, HttpContext httpContext, string? code = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(httpContext);

        var status = problem.Status ?? httpContext.Response.StatusCode;
        problem.Status = status;
        problem.Type ??= $"https://httpstatuses.io/{status}";
        problem.Title ??= ReasonPhrases.GetReasonPhrase(status);
        problem.Instance ??= httpContext.Request.Path;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (code is not null)
        {
            problem.Extensions["code"] = code;
        }
        else if (!problem.Extensions.ContainsKey("code"))
        {
            problem.Extensions["code"] = DefaultCode(status);
        }
    }

    /// <summary>Writes a problem response directly (outside MVC).</summary>
    public static Task WriteAsync(HttpContext httpContext, int status, string code, string detail)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var problem = new ProblemDetails { Status = status, Detail = detail };
        Enrich(problem, httpContext, code);
        httpContext.Response.StatusCode = status;
        return httpContext.Response.WriteAsJsonAsync(problem, options: null, contentType: ContentType, httpContext.RequestAborted);
    }

    public static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError,
    };

    private static string DefaultCode(int status) => status switch
    {
        StatusCodes.Status400BadRequest => ErrorCodes.ValidationFailed,
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthenticated,
        StatusCodes.Status403Forbidden => ErrorCodes.Forbidden,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status409Conflict => ErrorCodes.Conflict,
        StatusCodes.Status429TooManyRequests => ErrorCodes.RateLimited,
        >= 500 => ErrorCodes.ServerError,
        _ => $"http_{status}",
    };
}
