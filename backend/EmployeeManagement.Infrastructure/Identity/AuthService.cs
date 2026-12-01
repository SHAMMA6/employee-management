using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Auth;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>Authentication flows from PLAN §7.7.</summary>
public sealed partial class AuthService(
    UserManager<ApplicationUser> userManager,
    AppDbContext dbContext,
    JwtTokenService jwtTokens,
    RefreshTokenService refreshTokens,
    UserStatusService userStatus,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    // Hashing a dummy password for unknown users keeps response times similar, so user names cannot be probed by timing.
    private static readonly Lazy<string> DummyPasswordHash =
        new(() => new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), "Dummy-Password-For-Timing-1!"));

    public async Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await FindUserAsync(request.UserNameOrEmail.Trim());
        if (user is null)
        {
            userManager.PasswordHasher.VerifyHashedPassword(new ApplicationUser(), DummyPasswordHash.Value, request.Password);
            return AuthErrors.InvalidCredentials;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return AuthErrors.LockedOut;
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            if (await userManager.IsLockedOutAsync(user))
            {
                LogLockedOut(logger, user.Id);
                return AuthErrors.LockedOut;
            }

            return AuthErrors.InvalidCredentials;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        // Checked only after the password, so strangers cannot learn whether an account is active (PLAN §7.7).
        if (!await userStatus.IsActiveUncachedAsync(user.Id, cancellationToken))
        {
            return AuthErrors.AccountInactive;
        }

        user.LastLoginAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        return await StartSessionAsync(user, familyId: Guid.NewGuid(), cancellationToken);
    }

    public async Task<Result<AuthSession>> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return AuthErrors.RefreshInvalid;
        }

        var token = await refreshTokens.FindAsync(refreshToken, cancellationToken);
        if (token is null)
        {
            return AuthErrors.RefreshInvalid;
        }

        if (token.IsRevoked)
        {
            await RevokeFamilyForReuseAsync(token, cancellationToken);
            return AuthErrors.RefreshInvalid;
        }

        if (token.IsExpired(timeProvider.GetUtcNow().UtcDateTime))
        {
            return AuthErrors.RefreshInvalid;
        }

        var user = await userManager.FindByIdAsync(token.UserId.ToString());
        if (user is null || !await userStatus.IsActiveUncachedAsync(user.Id, cancellationToken))
        {
            await refreshTokens.RevokeFamilyAsync(token.FamilyId, RefreshTokenService.Reasons.AccountInactive, cancellationToken);
            return AuthErrors.RefreshInvalid;
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            async transactionToken =>
            {
                var (next, rawNext) = refreshTokens.Issue(user.Id, token.FamilyId);

                // Atomic: if a parallel request already used this token, treat it as reuse.
                if (!await refreshTokens.TryRevokeAsync(token.Id, RefreshTokenService.Reasons.Rotated, next.Id, transactionToken))
                {
                    dbContext.Entry(next).State = EntityState.Detached;
                    await RevokeFamilyForReuseAsync(token, transactionToken);
                    return Result<AuthSession>.Failure(AuthErrors.RefreshInvalid);
                }

                return Result<AuthSession>.Success(await CompleteSessionAsync(user, next, rawNext, transactionToken));
            },
            cancellationToken);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        if (await refreshTokens.FindAsync(refreshToken, cancellationToken) is { } token)
        {
            await refreshTokens.RevokeFamilyAsync(token.FamilyId, RefreshTokenService.Reasons.Logout, cancellationToken);
        }
    }

    public async Task<Result<AuthSession>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await FindCurrentUserAsync() is not { } user)
        {
            return AuthErrors.NotAuthenticated;
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                var changed = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
                if (!changed.Succeeded)
                {
                    return Result<AuthSession>.Failure(ToValidationError(changed));
                }

                user.MustChangePassword = false;
                await refreshTokens.RevokeAllForUserAsync(user.Id, RefreshTokenService.Reasons.PasswordChanged, token);
                return await StartSessionAsync(user, familyId: Guid.NewGuid(), token);
            },
            cancellationToken);
    }

    public async Task<Result<CurrentUserResponse>> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        if (await FindCurrentUserAsync() is not { } user)
        {
            return AuthErrors.NotAuthenticated;
        }

        return await BuildCurrentUserAsync(user, await userManager.GetRolesAsync(user), cancellationToken);
    }

    private async Task<Result<AuthSession>> StartSessionAsync(ApplicationUser user, Guid familyId, CancellationToken cancellationToken)
    {
        var (refresh, rawRefresh) = refreshTokens.Issue(user.Id, familyId);
        return await CompleteSessionAsync(user, refresh, rawRefresh, cancellationToken);
    }

    /// <summary>
    /// Saves the tracked changes (new refresh token, user updates) and builds the response. Saves through the unit of work so
    /// a concurrent change to the user (ConcurrencyStamp) surfaces as <see cref="ConcurrencyConflictException"/>, never as
    /// an EF Core exception.
    /// </summary>
    private async Task<AuthSession> CompleteSessionAsync(
        ApplicationUser user,
        RefreshToken refresh,
        string rawRefresh,
        CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpiresAtUtc) = jwtTokens.CreateAccessToken(user, roles);
        var profile = await BuildCurrentUserAsync(user, roles, cancellationToken);
        return new AuthSession(new AuthResponse(accessToken, accessExpiresAtUtc, profile), rawRefresh, refresh.ExpiresAtUtc);
    }

    private async Task<CurrentUserResponse> BuildCurrentUserAsync(
        ApplicationUser user,
        IList<string> roles,
        CancellationToken cancellationToken)
    {
        var userName = user.UserName ?? string.Empty;
        var displayName = userName;
        if (user.EmployeeId is { } employeeId)
        {
            displayName = await dbContext.Employees
                .Where(e => e.Id == employeeId)
                .Select(e => e.FirstName + " " + e.LastName)
                .FirstOrDefaultAsync(cancellationToken) ?? userName;
        }

        return new CurrentUserResponse(
            user.Id,
            userName,
            user.Email ?? string.Empty,
            displayName,
            roles.Order(StringComparer.Ordinal).ToArray(),
            user.EmployeeId,
            user.MustChangePassword);
    }

    private async Task<ApplicationUser?> FindUserAsync(string userNameOrEmail)
    {
        if (string.IsNullOrEmpty(userNameOrEmail))
        {
            return null;
        }

        return userNameOrEmail.Contains('@', StringComparison.Ordinal)
            ? await userManager.FindByEmailAsync(userNameOrEmail) ?? await userManager.FindByNameAsync(userNameOrEmail)
            : await userManager.FindByNameAsync(userNameOrEmail) ?? await userManager.FindByEmailAsync(userNameOrEmail);
    }

    private async Task<ApplicationUser?> FindCurrentUserAsync() =>
        currentUser.UserId is { } userId ? await userManager.FindByIdAsync(userId.ToString()) : null;

    private async Task RevokeFamilyForReuseAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeFamilyAsync(token.FamilyId, RefreshTokenService.Reasons.ReuseDetected, cancellationToken);
        LogRefreshReuse(logger, token.UserId, token.FamilyId);
    }

    private static Error ToValidationError(IdentityResult result)
    {
        var fieldErrors = result.Errors
            .GroupBy(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch) ? "currentPassword" : "newPassword")
            .ToDictionary(
                g => g.Key,
                g => g.Key == "currentPassword"
                    ? [AuthErrors.CurrentPasswordIncorrectMessage]
                    : g.Select(e => e.Description).ToArray());
        return Error.Validation(ErrorCodes.ValidationFailed, ErrorCodes.ValidationFailedMessage, fieldErrors);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected for user {UserId}; token family {FamilyId} revoked")]
    private static partial void LogRefreshReuse(ILogger logger, Guid userId, Guid familyId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} locked out after repeated failed sign-ins")]
    private static partial void LogLockedOut(ILogger logger, Guid userId);
}
