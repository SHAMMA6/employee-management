using EmployeeManagement.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// Last line of defense: logs the exception and returns a generic ProblemDetails. Stack traces and exception messages
/// never reach the client outside Development (PLAN §8 "No error leakage").
/// </summary>
public sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var (status, code, detail) = exception switch
        {
            // Services translate these into specific errors; these are fallbacks so a race never surfaces as a 500.
            UniqueConstraintViolationException => (StatusCodes.Status409Conflict, ErrorCodes.Conflict, ErrorCodes.ConflictMessage),
            ConcurrencyConflictException or DbUpdateConcurrencyException =>
                (StatusCodes.Status409Conflict, ErrorCodes.ConcurrencyConflict, ErrorCodes.ConcurrencyConflictMessage),
            BadHttpRequestException bad => (bad.StatusCode, $"http_{bad.StatusCode}", "The request could not be processed."),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.ServerError, ErrorCodes.ServerErrorMessage),
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
            if (environment.IsDevelopment())
            {
                detail = $"{exception.GetType().Name}: {exception.Message}";
            }
        }
        else
        {
            LogHandled(logger, exception.GetType().Name, httpContext.Request.Method, httpContext.Request.Path, status);
        }

        await ApiProblems.WriteAsync(httpContext, status, code, detail);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Path}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{ExceptionType} mapped to {Status} for {Method} {Path}")]
    private static partial void LogHandled(ILogger logger, string exceptionType, string method, string path, int status);
}
