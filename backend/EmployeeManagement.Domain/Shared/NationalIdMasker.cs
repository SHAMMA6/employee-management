using System.Text;

namespace EmployeeManagement.Domain.Shared;

/// <summary>Normalizes and masks National IDs (PLAN D-13). The full value is shown only in the admin edit form.</summary>
public static class NationalIdMasker
{
    public const char MaskCharacter = '•';
    private const int VisibleCharacters = 4;
    private const int MaskLength = 8;

    /// <summary>Trims, removes spaces and hyphens, and upper-cases the value.</summary>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character) || character == '-')
            {
                continue;
            }

            builder.Append(char.ToUpperInvariant(character));
        }

        return builder.ToString();
    }

    /// <summary>Returns <c>••••••••</c> followed by the last four characters, e.g. <c>••••••••5671</c>.</summary>
    public static string Mask(string? nationalId)
    {
        if (string.IsNullOrWhiteSpace(nationalId))
        {
            return string.Empty;
        }

        var normalized = Normalize(nationalId);
        var mask = new string(MaskCharacter, MaskLength);
        return normalized.Length <= VisibleCharacters ? mask : mask + normalized[^VisibleCharacters..];
    }
}
