using System.Globalization;
using System.Threading.RateLimiting;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Infrastructure.Identity;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>Rate limits (appsettings section <c>RateLimiting</c>; PLAN §8 S5).</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public int LoginPermitsPerMinute { get; set; } = 5;

    public int AttendancePermitsPerMinute { get; set; } = 10;
}

public static class RateLimitPolicies
{
    /// <summary>Fixed window per client IP.</summary>
    public const string Login = "login";

    /// <summary>Token bucket per signed-in user (check-in/check-out).</summary>
    public const string Attendance = "attendance";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitingOptions>().Bind(configuration.GetSection(RateLimitingOptions.SectionName));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(Login, httpContext =>
            {
                var limits = Limits(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(
                    ClientIp(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.LoginPermitsPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    });
            });

            options.AddPolicy(Attendance, httpContext =>
            {
                var limits = Limits(httpContext);
                var key = httpContext.User.FindFirst(AuthClaims.Subject)?.Value ?? ClientIp(httpContext);
                return RateLimitPartition.GetTokenBucketLimiter(
                    key,
                    _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = limits.AttendancePermitsPerMinute,
                        TokensPerPeriod = limits.AttendancePermitsPerMinute,
                        ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    });
            });

            options.OnRejected = (context, _) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : TimeSpan.FromMinutes(1);
                context.HttpContext.Response.Headers.RetryAfter =
                    Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                return new ValueTask(ApiProblems.WriteAsync(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    ErrorCodes.RateLimited,
                    ErrorCodes.RateLimitedMessage));
            };
        });

        return services;
    }

    private static RateLimitingOptions Limits(HttpContext httpContext) =>
        httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    private static string ClientIp(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
