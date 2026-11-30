namespace EmployeeManagement.Domain.Common;

internal static class Guard
{
    public static string RequiredText(string? value, string name, int maxLength, int minLength = 1)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length < minLength || trimmed.Length > maxLength)
        {
            throw new DomainException($"{name} must be between {minLength} and {maxLength} characters.");
        }

        return trimmed;
    }

    public static DateTime Utc(DateTime value, string name) =>
        value.Kind == DateTimeKind.Utc ? value : throw new DomainException($"{name} must be a UTC timestamp.");

    public static Guid NotEmpty(Guid value, string name) =>
        value != Guid.Empty ? value : throw new DomainException($"{name} is required.");
}
