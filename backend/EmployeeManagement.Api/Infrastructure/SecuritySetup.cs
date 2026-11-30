using System.Net;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>Transport and browser security settings (appsettings section <c>Security</c>; PLAN §8 S4).</summary>
public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>HTTPS redirection, plus HSTS outside Development. Off only for the HTTP-on-localhost Docker demo.</summary>
    public bool EnforceHttps { get; set; } = true;

    /// <summary>Front-end origins allowed by CORS (with credentials). Same-origin deployments behind nginx need none.</summary>
    public IList<string> AllowedOrigins { get; set; } = [];

    /// <summary>Reverse proxies whose X-Forwarded-For/Proto headers are trusted.</summary>
    public IList<string> KnownProxies { get; set; } = [];
}

public static class SecuritySetup
{
    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SecurityOptions>().Bind(configuration.GetSection(SecurityOptions.SectionName));

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<SecurityOptions>>((cors, security) =>
        {
            var origins = security.Value.AllowedOrigins.Where(o => !string.IsNullOrWhiteSpace(o)).ToArray();
            cors.AddDefaultPolicy(policy =>
            {
                if (origins.Length > 0)
                {
                    policy.WithOrigins(origins)
                        .AllowCredentials()
                        .AllowAnyHeader()
                        .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                        .WithExposedHeaders("Content-Disposition", "Retry-After");
                }
            });
        });

        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<SecurityOptions>>((forwarded, security) =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var proxy in security.Value.KnownProxies)
            {
                if (IPAddress.TryParse(proxy, out var address))
                {
                    forwarded.KnownProxies.Add(address);
                }
            }
        });

        services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
        return services;
    }
}

/// <summary>
/// Security headers on every response, including error responses (set in <c>OnStarting</c>, which runs after the exception
/// handler clears headers). Swagger UI gets no CSP because it needs inline scripts; nginx adds the SPA's CSP (PLAN §11.4).
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            if (!context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase))
            {
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            }

            if (context.Request.Path.StartsWithSegments(RefreshTokenCookie.Path, StringComparison.OrdinalIgnoreCase))
            {
                headers.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
