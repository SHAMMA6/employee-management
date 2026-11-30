using System.Security.Cryptography;

namespace EmployeeManagement.Application.Employees;

/// <summary>
/// Temporary passwords for new accounts and admin resets (PLAN §7.6): 14 characters from a cryptographic RNG, at least one
/// of each class, and no look-alike characters (0/O, 1/l/I) so they can be read out or typed without mistakes.
/// </summary>
public static class TemporaryPasswordGenerator
{
    public const int Length = 14;
    public const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const string Lower = "abcdefghijkmnpqrstuvwxyz";
    public const string Digits = "23456789";
    public const string Symbols = "!@#$%^&*-_=+?";

    private const string All = Upper + Lower + Digits + Symbols;

    public static string Generate()
    {
        var characters = new char[Length];
        characters[0] = Pick(Upper);
        characters[1] = Pick(Lower);
        characters[2] = Pick(Digits);
        characters[3] = Pick(Symbols);
        for (var i = 4; i < Length; i++)
        {
            characters[i] = Pick(All);
        }

        // Fisher–Yates shuffle so the guaranteed classes are not always at the start.
        for (var i = characters.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (characters[i], characters[j]) = (characters[j], characters[i]);
        }

        return new string(characters);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}
