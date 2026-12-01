using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>Account operations for the employee use cases, on top of ASP.NET Core Identity.</summary>
public sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    AppDbContext dbContext,
    RefreshTokenService refreshTokens,
    ActiveUserCache activeUserCache,
    TimeProvider timeProvider) : IIdentityService
{
    private static readonly string AdminRole = nameof(EmployeeRole.Admin);
    private static readonly string NormalizedAdminRole = AdminRole.ToUpperInvariant(); // Identity's default normalizer

    public async Task<UserAccount?> FindByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking()
            .Where(u => u.EmployeeId == employeeId)
            .Select(u => new { u.Id, u.UserName, u.Email, u.IsActive })
            .FirstOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return null;
        }

        var isAdmin = await AdminUsers().AnyAsync(id => id == user.Id, cancellationToken);
        return new UserAccount(
            user.Id,
            user.UserName ?? string.Empty,
            user.Email ?? string.Empty,
            isAdmin ? EmployeeRole.Admin : EmployeeRole.Employee,
            user.IsActive);
    }

    public Task<bool> EmailInUseAsync(string email, Guid? excludingUserId, CancellationToken cancellationToken)
    {
        var normalized = userManager.NormalizeEmail(email);
        return dbContext.Users.AnyAsync(u => u.NormalizedEmail == normalized && u.Id != excludingUserId, cancellationToken);
    }

    public async Task<Result<Guid>> CreateUserAsync(NewUserAccount account, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        var user = new ApplicationUser
        {
            UserName = account.UserName,
            Email = account.Email,
            EmailConfirmed = true,
            EmployeeId = account.EmployeeId,
            IsActive = account.IsActive,
            MustChangePassword = account.MustChangePassword,
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            LockoutEnabled = true,
        };

        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return ToError(created);
        }

        var roleAdded = await userManager.AddToRoleAsync(user, account.Role.ToString());
        return roleAdded.Succeeded ? user.Id : ToError(roleAdded);
    }

    public async Task<Result> UpdateAccountAsync(Guid userId, string email, EmployeeRole role, CancellationToken cancellationToken)
    {
        if (await userManager.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return EmployeeErrors.AccountMissing;
        }

        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            var emailSet = await userManager.SetEmailAsync(user, email);
            if (!emailSet.Succeeded)
            {
                return ToError(emailSet);
            }

            // Admin-managed accounts: the admin vouches for the address (no email delivery in scope).
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Count != 1 || currentRoles[0] != role.ToString())
        {
            await userManager.RemoveFromRolesAsync(user, currentRoles);
            var roleAdded = await userManager.AddToRoleAsync(user, role.ToString());
            if (!roleAdded.Succeeded)
            {
                return ToError(roleAdded);
            }
        }

        return Result.Success();
    }

    public async Task SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken)
    {
        if (await userManager.FindByIdAsync(userId.ToString()) is { } user && user.IsActive != isActive)
        {
            user.IsActive = isActive;
            await userManager.UpdateAsync(user);
        }

        activeUserCache.Invalidate(userId);
    }

    public async Task<Result> ResetPasswordAsync(Guid userId, string temporaryPassword, CancellationToken cancellationToken)
    {
        if (await userManager.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return EmployeeErrors.AccountMissing;
        }

        await userManager.RemovePasswordAsync(user);
        var added = await userManager.AddPasswordAsync(user, temporaryPassword);
        if (!added.Succeeded)
        {
            return ToError(added);
        }

        user.MustChangePassword = true;
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        await userManager.UpdateAsync(user);
        return Result.Success();
    }

    public async Task RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeAllForUserAsync(userId, RefreshTokenService.Reasons.AdminAction, cancellationToken);
        activeUserCache.Invalidate(userId);
    }

    public Task<int> CountOtherActiveAdminsAsync(Guid excludingUserId, CancellationToken cancellationToken)
    {
        var adminIds = AdminUsers();
        return dbContext.Users.CountAsync(
            u => u.Id != excludingUserId
                && u.IsActive
                && adminIds.Contains(u.Id)
                && (u.EmployeeId == null || dbContext.Employees.Any(e => e.Id == u.EmployeeId && e.IsActive)),
            cancellationToken);
    }

    /// <remarks>
    /// A no-op <c>UPDATE</c> of the Admin role row: SQL Server takes an exclusive row lock for it and keeps it until the
    /// transaction commits or rolls back, so every admin-removing transaction queues here, and the count that follows reads
    /// the committed result of the previous one. Plain EF (no raw SQL, no lock hints); unlike SERIALIZABLE isolation it does
    /// not depend on deadlock detection and retries, and it locks one row that only role look-ups read, briefly.
    /// </remarks>
    public async Task LockAdminRosterAsync(CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The admin roster lock is only meaningful inside a transaction.");
        }

        await dbContext.Roles
            .Where(r => r.NormalizedName == NormalizedAdminRole) // seek on Identity's RoleNameIndex: locks just this row
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Name, r => r.Name), cancellationToken);
    }

    private IQueryable<Guid> AdminUsers() =>
        from userRole in dbContext.UserRoles
        join role in dbContext.Roles on userRole.RoleId equals role.Id
        where role.Name == AdminRole
        select userRole.UserId;

    private static Error ToError(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return EmployeeErrors.EmailTaken;
        }

        var fieldErrors = result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password"
                : e.Code.Contains("Email", StringComparison.Ordinal) ? "email"
                : "account")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        return Error.Validation(ErrorCodes.ValidationFailed, ErrorCodes.ValidationFailedMessage, fieldErrors);
    }
}
