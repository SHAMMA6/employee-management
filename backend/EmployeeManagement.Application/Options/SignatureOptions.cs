using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Options;

/// <summary>Signature upload limits and storage (appsettings section <c>Signatures</c>; PLAN D-10).</summary>
public sealed class SignatureOptions
{
    public const string SectionName = "Signatures";

    public long MaxBytes { get; set; } = 1_048_576;

    public int MaxWidth { get; set; } = 2000;

    public int MaxHeight { get; set; } = 2000;

    /// <summary>Directory outside the web root. Relative paths resolve against the app's content root.</summary>
    public string StoragePath { get; set; } = "App_Data/signatures";
}

public sealed class SignatureOptionsValidator : IValidateOptions<SignatureOptions>
{
    private const long MaxAllowedBytes = 10 * 1_048_576;
    private const int MaxAllowedPixels = 10_000;

    public ValidateOptionsResult Validate(string? name, SignatureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var result = new ValidateOptionsResultBuilder();

        if (options.MaxBytes is < 1 or > MaxAllowedBytes)
        {
            result.AddError($"MaxBytes must be between 1 and {MaxAllowedBytes}.", nameof(options.MaxBytes));
        }

        if (options.MaxWidth is < 1 or > MaxAllowedPixels || options.MaxHeight is < 1 or > MaxAllowedPixels)
        {
            result.AddError($"MaxWidth and MaxHeight must be between 1 and {MaxAllowedPixels}.", nameof(options.MaxWidth));
        }

        if (string.IsNullOrWhiteSpace(options.StoragePath))
        {
            result.AddError("StoragePath is required.", nameof(options.StoragePath));
        }

        return result.Build();
    }
}
