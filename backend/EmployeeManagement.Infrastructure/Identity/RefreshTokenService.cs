using System.Security.Cryptography;
using System.Text;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>
/// Refresh tokens: 256-bit random values handed to the browser once, stored only as SHA-256 hashes, rotated on every use
/// and grouped in families so reuse of a revoked token can revoke the whole chain (PLAN D-20).
/// </summary>
public sealed class RefreshTokenService(AppDbContext dbContext, IOptions<JwtOptions> options, TimeProvider timeProvider, ICurrentUser currentUser)
{
    public static class Reasons
    {
        public const string Rotated = "rotated";
        public const string ReuseDetected = "reuse_detected";
        public const string Logout = "logout";
        public const string PasswordChanged = "password_changed";
        public const string AccountInactive = "account_inactive";
        public const string AdminAction = "admin_action";
    }

    /// <summary>Base64 SHA-256 (always 44 characters).</summary>
    public static string Hash(string rawToken) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    /// <summary>Creates and tracks a new token. The caller saves. Returns the raw value for the cookie.</summary>
    public (RefreshToken Entity, string RawToken) Issue(Guid userId, Guid familyId)
    {
        var rawToken = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var entity = RefreshToken.Issue(userId, Hash(rawToken), familyId, now, now.AddDays(options.Value.RefreshTokenDays), currentUser.IpAddress);
        dbContext.RefreshTokens.Add(entity);
        return (entity, rawToken);
    }

    public Task<RefreshToken?> FindAsync(string rawToken, CancellationToken cancellationToken)
    {
        var hash = Hash(rawToken);
        return dbContext.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    /// <summary>
    /// Atomically marks one token as used. Returns false when another request already revoked it, which is treated as reuse.
    /// </summary>
    public async Task<bool> TryRevokeAsync(Guid tokenId, string reason, Guid? replacedByTokenId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var updated = await dbContext.RefreshTokens
            .Where(t => t.Id == tokenId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.RevokedAtUtc, now)
                    .SetProperty(t => t.RevokedReason, reason)
                    .SetProperty(t => t.ReplacedByTokenId, replacedByTokenId),
                cancellationToken);
        return updated == 1;
    }

    public Task<int> RevokeFamilyAsync(Guid familyId, string reason, CancellationToken cancellationToken) =>
        RevokeWhereAsync(t => t.FamilyId == familyId, reason, cancellationToken);

    /// <summary>Signs the user out everywhere (password change, deactivation, deletion, password reset).</summary>
    public Task<int> RevokeAllForUserAsync(Guid userId, string reason, CancellationToken cancellationToken) =>
        RevokeWhereAsync(t => t.UserId == userId, reason, cancellationToken);

    private Task<int> RevokeWhereAsync(
        System.Linq.Expressions.Expression<Func<RefreshToken, bool>> predicate,
        string reason,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return dbContext.RefreshTokens
            .Where(predicate)
            .Where(t => t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.RevokedAtUtc, now).SetProperty(t => t.RevokedReason, reason),
                cancellationToken);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
