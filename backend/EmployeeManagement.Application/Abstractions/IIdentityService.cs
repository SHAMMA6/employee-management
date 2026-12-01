using EmployeeManagement.Application.Common;
using EmployeeManagement.Domain.Employees;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>The user account linked to an employee profile.</summary>
public sealed record UserAccount(Guid UserId, string UserName, string Email, EmployeeRole Role, bool IsActive);

/// <summary>A new account: user name = employee number (PLAN D-08).</summary>
public sealed record NewUserAccount(
    string UserName,
    string Email,
    Guid EmployeeId,
    EmployeeRole Role,
    bool IsActive,
    bool MustChangePassword);

/// <summary>Account operations used by the employee use cases (implemented with ASP.NET Core Identity).</summary>
public interface IIdentityService
{
    Task<UserAccount?> FindByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<bool> EmailInUseAsync(string email, Guid? excludingUserId, CancellationToken cancellationToken);

    /// <summary>Creates the account with a password. Fails with a 409 email error or a 400 validation error.</summary>
    Task<Result<Guid>> CreateUserAsync(NewUserAccount account, string password, CancellationToken cancellationToken);

    Task<Result> UpdateAccountAsync(Guid userId, string email, EmployeeRole role, CancellationToken cancellationToken);

    Task SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken);

    /// <summary>Sets a new temporary password, requires a change at next sign-in and clears any lockout.</summary>
    Task<Result> ResetPasswordAsync(Guid userId, string temporaryPassword, CancellationToken cancellationToken);

    /// <summary>Revokes every refresh token and drops the cached active status, so the user is signed out everywhere.</summary>
    Task RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Active administrators other than <paramref name="excludingUserId"/> (for the last-admin guard, PLAN D-28).</summary>
    Task<int> CountOtherActiveAdminsAsync(Guid excludingUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Serializes changes that can remove an active administrator (deactivate, delete, demote; PLAN D-28): holds an exclusive
    /// database lock until the current transaction ends, so a concurrent removal waits and then sees this one's result.
    /// Must be called inside <see cref="IUnitOfWork.ExecuteInTransactionAsync(Func{CancellationToken, Task}, CancellationToken)"/>
    /// (or a sibling), before the last-admin check.
    /// </summary>
    Task LockAdminRosterAsync(CancellationToken cancellationToken);
}
