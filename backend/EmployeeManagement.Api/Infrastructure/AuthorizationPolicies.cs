using EmployeeManagement.Application.Auth;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>Authorization policies (PLAN §6.1, §8 S3). Every endpoint is authenticated unless marked anonymous.</summary>
public static class AuthorizationPolicies
{
    public const string AdminOnly = nameof(AdminOnly);

    /// <summary>Authenticated and linked to an employee profile (<c>employee_id</c> claim).</summary>
    public const string EmployeeSelfService = nameof(EmployeeSelfService);

    /// <summary>Authenticated, even while a temporary password must still be changed. Only for the auth endpoints.</summary>
    public const string AllowPasswordChange = nameof(AllowPasswordChange);

    public static void Configure(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var authenticated = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PasswordChangeNotRequiredRequirement())
            .Build();

        // Deny by default: endpoints without [Authorize]/[AllowAnonymous] still require a signed-in user.
        options.FallbackPolicy = authenticated;
        options.DefaultPolicy = authenticated;

        options.AddPolicy(AdminOnly, policy => policy
            .Combine(authenticated)
            .RequireRole(nameof(EmployeeRole.Admin)));

        options.AddPolicy(EmployeeSelfService, policy => policy
            .Combine(authenticated)
            .RequireClaim(AuthClaims.EmployeeId));

        options.AddPolicy(AllowPasswordChange, policy => policy.RequireAuthenticatedUser());
    }
}

/// <summary>Fails while the token carries <c>must_change_password</c> (PLAN §6.1 password-change gate).</summary>
public sealed class PasswordChangeNotRequiredRequirement
    : AuthorizationHandler<PasswordChangeNotRequiredRequirement>, IAuthorizationRequirement
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PasswordChangeNotRequiredRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.User.HasClaim(AuthClaims.MustChangePassword, "true"))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Turns authorization failures into ProblemDetails: a pending password change gets its own code, so the UI can send the
/// user to the change-password page; everything else falls through to the JwtBearer challenge/forbid events.
/// </summary>
public sealed class ProblemDetailsAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(authorizeResult);

        if (authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<PasswordChangeNotRequiredRequirement>().Any() == true)
        {
            return ApiProblems.WriteAsync(
                context,
                StatusCodes.Status403Forbidden,
                AuthErrors.PasswordChangeRequiredCode,
                AuthErrors.PasswordChangeRequiredMessage);
        }

        return _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
