using EmployeeManagement.Application.Auth;
using EmployeeManagement.Application.Common;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>Sign-in, token refresh with rotation, sign-out and password change (PLAN §7.7).</summary>
public interface IAuthService
{
    Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Rotates the refresh token. Presenting a revoked token revokes its whole family (reuse detection).</summary>
    Task<Result<AuthSession>> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes the refresh-token family. Always succeeds.</summary>
    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Changes the current user's password, clears the temporary-password flag and starts a new session.</summary>
    Task<Result<AuthSession>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);

    Task<Result<CurrentUserResponse>> GetCurrentUserAsync(CancellationToken cancellationToken);
}
