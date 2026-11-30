using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Options;

/// <summary>Employee validation settings (appsettings section <c>Employees</c>; PLAN D-13, D-14, D-16).</summary>
public sealed class EmployeeOptions
{
    public const string SectionName = "Employees";

    /// <summary>Pattern for the normalized National ID.</summary>
    public string NationalIdPattern { get; set; } = "^[A-Z0-9]{5,20}$";

    /// <summary>ISO 3166 region used to parse phone numbers written without a country code.</summary>
    public string DefaultPhoneRegion { get; set; } = "AE";

    public int MinimumAge { get; set; } = 18;

    public int MaximumAge { get; set; } = 100;
}

public sealed class EmployeeOptionsValidator : IValidateOptions<EmployeeOptions>
{
    public ValidateOptionsResult Validate(string? name, EmployeeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var result = new ValidateOptionsResultBuilder();

        if (!IsValidPattern(options.NationalIdPattern))
        {
            result.AddError("NationalIdPattern must be a valid regular expression.", nameof(options.NationalIdPattern));
        }

        if (options.DefaultPhoneRegion is not { Length: 2 } region || !region.All(char.IsAsciiLetterUpper))
        {
            result.AddError("DefaultPhoneRegion must be a two-letter upper-case region code, e.g. AE.", nameof(options.DefaultPhoneRegion));
        }

        if (options.MinimumAge < 0 || options.MinimumAge >= options.MaximumAge || options.MaximumAge > 150)
        {
            result.AddError("Ages must satisfy 0 <= MinimumAge < MaximumAge <= 150.", nameof(options.MinimumAge));
        }

        return result.Build();
    }

    private static bool IsValidPattern(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        try
        {
            _ = new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
