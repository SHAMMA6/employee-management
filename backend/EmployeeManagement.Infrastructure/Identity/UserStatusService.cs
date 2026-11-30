using System.Collections.Concurrent;
using EmployeeManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>
/// Remembers whether a user may use the API for 60 seconds, so deactivation takes effect within a minute without a
/// database query on every request (PLAN §7.7, Should). Singleton; expiry uses <see cref="TimeProvider"/>.
/// </summary>
public sealed class ActiveUserCache(TimeProvider timeProvider)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<Guid, (bool IsActive, DateTimeOffset ExpiresAt)> _entries = new();

    public bool TryGet(Guid userId, out bool isActive)
    {
        if (_entries.TryGetValue(userId, out var entry) && entry.ExpiresAt > timeProvider.GetUtcNow())
        {
            isActive = entry.IsActive;
            return true;
        }

        isActive = false;
        return false;
    }

    public void Set(Guid userId, bool isActive) => _entries[userId] = (isActive, timeProvider.GetUtcNow() + Lifetime);

    /// <summary>Forget a user immediately, e.g. right after an admin deactivates or deletes them.</summary>
    public void Invalidate(Guid userId) => _entries.TryRemove(userId, out _);
}

/// <summary>Answers "may this account use the API right now?": the user is active and its employee profile, if any, is active and not deleted.</summary>
public sealed class UserStatusService(AppDbContext dbContext, ActiveUserCache cache)
{
    public async Task<bool> IsActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (cache.TryGet(userId, out var cached))
        {
            return cached;
        }

        var isActive = await IsActiveQuery(dbContext, userId).AnyAsync(cancellationToken);
        cache.Set(userId, isActive);
        return isActive;
    }

    /// <summary>Uncached check used at login and refresh.</summary>
    public Task<bool> IsActiveUncachedAsync(Guid userId, CancellationToken cancellationToken) =>
        IsActiveQuery(dbContext, userId).AnyAsync(cancellationToken);

    // The Employee query filter hides soft-deleted profiles, so a deleted profile makes the account inactive.
    private static IQueryable<ApplicationUser> IsActiveQuery(AppDbContext db, Guid userId) =>
        db.Users.Where(u => u.Id == userId
            && u.IsActive
            && (u.EmployeeId == null || db.Employees.Any(e => e.Id == u.EmployeeId && e.IsActive)));
}
