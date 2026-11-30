using EmployeeManagement.Application.Auth;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>JWT bearer authentication, authorization policies and their ProblemDetails responses.</summary>
public static class AuthSetup
{
    private const string InactiveAccountItem = "ems.inactive_account";

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>(ConfigureJwtBearer);

        services.AddAuthorization(AuthorizationPolicies.Configure);
        services.AddSingleton<IAuthorizationHandler, PasswordChangeNotRequiredRequirement>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationResultHandler>();
        return services;
    }

    private static void ConfigureJwtBearer(JwtBearerOptions options, IOptions<JwtOptions> jwtOptions, TimeProvider timeProvider)
    {
        var jwt = jwtOptions.Value;

        options.MapInboundClaims = false; // keep "sub", "role", "employee_id" as issued
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = JwtTokenService.CreateSigningKey(jwt.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AuthClaims.Name,
            RoleClaimType = AuthClaims.Role,

            // Lifetime uses the app's TimeProvider (the same clock that issued the token), not the machine clock.
            LifetimeValidator = (notBefore, expires, _, parameters) =>
            {
                var now = timeProvider.GetUtcNow().UtcDateTime;
                return (notBefore is null || notBefore.Value <= now + parameters.ClockSkew)
                    && expires is not null
                    && expires.Value > now - parameters.ClockSkew;
            },
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = RejectInactiveUsersAsync,
            OnChallenge = WriteChallengeAsync,
            OnForbidden = context => ApiProblems.WriteAsync(
                context.HttpContext,
                StatusCodes.Status403Forbidden,
                ErrorCodes.Forbidden,
                ErrorCodes.ForbiddenMessage),
        };
    }

    /// <summary>A deactivated or deleted user's token stops working within a minute (cached check, PLAN §7.7).</summary>
    private static async Task RejectInactiveUsersAsync(TokenValidatedContext context)
    {
        var subject = context.Principal?.FindFirst(AuthClaims.Subject)?.Value;
        if (!Guid.TryParse(subject, out var userId))
        {
            context.Fail("The token has no valid subject.");
            return;
        }

        var status = context.HttpContext.RequestServices.GetRequiredService<UserStatusService>();
        if (!await status.IsActiveAsync(userId, context.HttpContext.RequestAborted))
        {
            context.HttpContext.Items[InactiveAccountItem] = true;
            context.Fail("The account is inactive.");
        }
    }

    private static Task WriteChallengeAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        context.Response.Headers.WWWAuthenticate = context.AuthenticateFailure is null
            ? "Bearer"
            : "Bearer error=\"invalid_token\"";

        return context.HttpContext.Items.ContainsKey(InactiveAccountItem)
            ? ApiProblems.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, AuthErrors.AccountInactive.Code, AuthErrors.AccountInactiveMessage)
            : ApiProblems.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, ErrorCodes.Unauthenticated, ErrorCodes.UnauthenticatedMessage);
    }
}
