namespace EmployeeManagement.Domain.Shared;

/// <summary>Computes age in whole years. Age is never stored (PLAN D-16).</summary>
public static class AgeCalculator
{
    /// <summary>
    /// Age on <paramref name="today"/>. Someone born on 29 February becomes a year older on 1 March in non-leap years.
    /// </summary>
    public static int CalculateAge(DateOnly dateOfBirth, DateOnly today)
    {
        if (dateOfBirth > today)
        {
            throw new ArgumentOutOfRangeException(nameof(dateOfBirth), "Date of birth cannot be after today.");
        }

        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }
}
