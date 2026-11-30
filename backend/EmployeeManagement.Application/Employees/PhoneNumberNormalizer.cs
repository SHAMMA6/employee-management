using PhoneNumbers;

namespace EmployeeManagement.Application.Employees;

/// <summary>Parses and validates phone numbers with libphonenumber and returns E.164 (PLAN D-14).</summary>
public static class PhoneNumberNormalizer
{
    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    /// <summary>
    /// <c>050 123 4567</c> (region AE) and <c>+971 50 123 4567</c> both become <c>+971501234567</c>.
    /// Returns false for unparsable or invalid numbers.
    /// </summary>
    public static bool TryNormalize(string? input, string defaultRegion, out string e164)
    {
        e164 = string.Empty;
        if (string.IsNullOrWhiteSpace(input) || input.Length > 32)
        {
            return false;
        }

        try
        {
            var number = Util.Parse(input, defaultRegion);
            if (!Util.IsValidNumber(number))
            {
                return false;
            }

            e164 = Util.Format(number, PhoneNumberFormat.E164);
            return true;
        }
        catch (NumberParseException)
        {
            return false;
        }
    }
}
