using System.Text;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// Refuses to start with unsafe configuration (PLAN D-23, D-30, §8 S13). Every environment needs a real signing key;
/// Production additionally forbids demo features and requires HTTPS and a configured admin password.
/// </summary>
public static class StartupGuards
{
    private const int MinimumKeyBytes = 32;
    private const int MinimumDistinctKeyCharacters = 16;

    public static IReadOnlyList<string> Validate(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var errors = new List<string>();
        var signingKey = configuration["Jwt:SigningKey"] ?? string.Empty;

        if (Encoding.UTF8.GetByteCount(signingKey) < MinimumKeyBytes)
        {
            errors.Add($"Jwt:SigningKey must be at least {MinimumKeyBytes} bytes. Run scripts/setup, or set it with user-secrets or an environment variable.");
        }

        if (!environment.IsProduction())
        {
            return errors;
        }

        if (signingKey.Distinct().Count() < MinimumDistinctKeyCharacters)
        {
            errors.Add("Jwt:SigningKey is too weak for Production. Use a long random value.");
        }

        if (configuration.GetValue<bool>("DemoClock:Enabled"))
        {
            errors.Add("DemoClock:Enabled must be false in Production.");
        }

        if (configuration.GetValue<bool>("Seed:DemoData"))
        {
            errors.Add("Seed:DemoData must be false in Production.");
        }

        if (configuration.GetValue("Database:SeedOnStartup", defaultValue: true)
            && string.IsNullOrWhiteSpace(configuration["Seed:AdminPassword"]))
        {
            errors.Add("Seed:AdminPassword must be set in Production (environment variable or Key Vault).");
        }

        if (!configuration.GetValue("Security:EnforceHttps", defaultValue: true))
        {
            errors.Add("Security:EnforceHttps must be true in Production.");
        }

        return errors;
    }

    public static void EnsureSafe(IConfiguration configuration, IHostEnvironment environment)
    {
        var errors = Validate(configuration, environment);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Unsafe configuration for environment '{environment.EnvironmentName}':{Environment.NewLine}- "
                + string.Join($"{Environment.NewLine}- ", errors));
        }
    }
}
