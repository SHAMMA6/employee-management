using System.Text;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>Token settings (appsettings section <c>Jwt</c>; PLAN D-20). The signing key comes from secrets only.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "ems-api";

    public string Audience { get; set; } = "ems-web";

    /// <summary>HMAC-SHA256 key, at least 32 bytes. Never committed (user-secrets, <c>.env</c>, Key Vault).</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var result = new ValidateOptionsResultBuilder();

        if (string.IsNullOrWhiteSpace(options.Issuer) || string.IsNullOrWhiteSpace(options.Audience))
        {
            result.AddError("Jwt:Issuer and Jwt:Audience are required.");
        }

        if (Encoding.UTF8.GetByteCount(options.SigningKey ?? string.Empty) < JwtOptions.MinimumKeyBytes)
        {
            result.AddError($"Jwt:SigningKey must be at least {JwtOptions.MinimumKeyBytes} bytes. Run scripts/setup or set it as a secret.", nameof(options.SigningKey));
        }

        if (options.AccessTokenMinutes is < 1 or > 60)
        {
            result.AddError("Jwt:AccessTokenMinutes must be between 1 and 60.", nameof(options.AccessTokenMinutes));
        }

        if (options.RefreshTokenDays is < 1 or > 30)
        {
            result.AddError("Jwt:RefreshTokenDays must be between 1 and 30.", nameof(options.RefreshTokenDays));
        }

        return result.Build();
    }
}
