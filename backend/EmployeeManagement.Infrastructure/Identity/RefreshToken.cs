namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>
/// A refresh token, stored only as a SHA-256 hash. Tokens issued from one login share a <see cref="FamilyId"/>; presenting a
/// revoked token revokes the whole family (PLAN D-20).
/// </summary>
public sealed class RefreshToken
{
    public const int TokenHashLength = 44;
    public const int RevokedReasonMaxLength = 50;
    public const int IpAddressMaxLength = 45;

    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>Base64 SHA-256 of the raw token (44 characters). The raw token is never stored.</summary>
    public string TokenHash { get; private set; } = string.Empty;

    public Guid FamilyId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public string? RevokedReason { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public string? CreatedByIp { get; private set; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;

    public static RefreshToken Issue(
        Guid userId,
        string tokenHash,
        Guid familyId,
        DateTime createdAtUtc,
        DateTime expiresAtUtc,
        string? createdByIp) =>
        new()
        {
            UserId = userId,
            TokenHash = tokenHash,
            FamilyId = familyId,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc,
            CreatedByIp = createdByIp is { Length: > IpAddressMaxLength } ? createdByIp[..IpAddressMaxLength] : createdByIp,
        };

    public void Revoke(DateTime revokedAtUtc, string reason, Guid? replacedByTokenId = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = revokedAtUtc;
        RevokedReason = reason.Length > RevokedReasonMaxLength ? reason[..RevokedReasonMaxLength] : reason;
        ReplacedByTokenId = replacedByTokenId;
    }
}
