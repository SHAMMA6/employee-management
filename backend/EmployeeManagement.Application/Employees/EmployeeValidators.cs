using System.Net.Mail;
using System.Text.RegularExpressions;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Domain.Shared;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Employees;

/// <summary>Employee field rules from PLAN §7.1. The server is authoritative; Angular mirrors them for UX.</summary>
public static partial class EmployeeRules
{
    public const int EmailMaxLength = 256;

    [GeneratedRegex(@"^[\p{L}\p{M}][\p{L}\p{M} '.\-]*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NamePattern();

    public static IRuleBuilderOptions<T, string> ValidPersonName<T>(this IRuleBuilder<T, string> rule, string label) =>
        rule.NotEmpty().WithMessage($"{label} is required.")
            .Must(value => value.Trim().Length is >= Employee.NameMinLength and <= Employee.NameMaxLength)
            .WithMessage($"{label} must be {Employee.NameMinLength} to {Employee.NameMaxLength} characters.")
            .Must(value => NamePattern().IsMatch(value.Trim()))
            .WithMessage($"{label} can contain letters, spaces, apostrophes, hyphens and dots only.");

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Email is required.")
            .MaximumLength(EmailMaxLength).WithMessage($"Email must be at most {EmailMaxLength} characters.")
            .Must(IsValidEmail).WithMessage("Enter a valid email address.");

    public static IRuleBuilderOptions<T, string> ValidPhoneNumber<T>(this IRuleBuilder<T, string> rule, EmployeeOptions options) =>
        rule.NotEmpty().WithMessage("Phone number is required.")
            .Must(value => PhoneNumberNormalizer.TryNormalize(value, options.DefaultPhoneRegion, out _))
            .WithMessage("Enter a valid phone number.");

    public static IRuleBuilderOptions<T, string> ValidNationalId<T>(this IRuleBuilder<T, string> rule, EmployeeOptions options)
    {
        var pattern = new Regex(options.NationalIdPattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return rule.NotEmpty().WithMessage("National ID is required.")
            .Must(value => pattern.IsMatch(NationalIdMasker.Normalize(value)))
            .WithMessage("National ID must be 5 to 20 letters or digits (spaces and hyphens are ignored).");
    }

    public static IRuleBuilderOptions<T, DateOnly> ValidDateOfBirth<T>(this IRuleBuilder<T, DateOnly> rule, EmployeeOptions options, IBusinessClock clock) =>
        rule.NotEmpty().WithMessage("Date of birth is required.")
            .Must(value => value <= clock.Now().Date).WithMessage("Date of birth cannot be in the future.")
            .Must(value => AgeCalculator.CalculateAge(value, clock.Now().Date) is var age && age >= options.MinimumAge && age <= options.MaximumAge)
            .WithMessage($"The employee must be between {options.MinimumAge} and {options.MaximumAge} years old.");

    private static bool IsValidEmail(string value) =>
        MailAddress.TryCreate(value.Trim(), out var address)
        && address.Address == value.Trim()
        && address.Host.Contains('.', StringComparison.Ordinal);
}

public sealed class CreateEmployeeRequestValidator : AbstractValidator<CreateEmployeeRequest>
{
    public CreateEmployeeRequestValidator(IOptions<EmployeeOptions> options, IBusinessClock clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        var settings = options.Value;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.FirstName).ValidPersonName("First name");
        RuleFor(r => r.LastName).ValidPersonName("Last name");
        RuleFor(r => r.Email).ValidEmail();
        RuleFor(r => r.PhoneNumber).ValidPhoneNumber(settings);
        RuleFor(r => r.NationalId).ValidNationalId(settings);
        RuleFor(r => r.DateOfBirth).ValidDateOfBirth(settings, clock);
        RuleFor(r => r.Role).IsInEnum().WithMessage("Role must be Admin or Employee.");
    }
}

public sealed class UpdateEmployeeRequestValidator : AbstractValidator<UpdateEmployeeRequest>
{
    public UpdateEmployeeRequestValidator(IOptions<EmployeeOptions> options, IBusinessClock clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        var settings = options.Value;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.FirstName).ValidPersonName("First name");
        RuleFor(r => r.LastName).ValidPersonName("Last name");
        RuleFor(r => r.Email).ValidEmail();
        RuleFor(r => r.PhoneNumber).ValidPhoneNumber(settings);
        RuleFor(r => r.NationalId).ValidNationalId(settings);
        RuleFor(r => r.DateOfBirth).ValidDateOfBirth(settings, clock);
        RuleFor(r => r.Role).IsInEnum().WithMessage("Role must be Admin or Employee.");
        RuleFor(r => r.RowVersion)
            .NotEmpty().WithMessage("Row version is required.")
            .Must(value => RowVersionCodec.TryDecode(value, out _)).WithMessage("Row version is invalid.");
    }
}

public sealed class EmployeeListQueryValidator : AbstractValidator<EmployeeListQuery>
{
    public EmployeeListQueryValidator()
    {
        RuleFor(q => q.SortBy)
            .Must(EmployeeSort.IsAllowed)
            .WithMessage($"Sort by must be one of: {string.Join(", ", EmployeeSort.Fields)}.");
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.SortDirection).IsInEnum();
    }
}

/// <summary>RowVersion travels as base64 in JSON.</summary>
public static class RowVersionCodec
{
    public static string Encode(byte[] rowVersion) => Convert.ToBase64String(rowVersion);

    public static bool TryDecode(string? value, out byte[] rowVersion)
    {
        rowVersion = [];
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var buffer = new byte[value.Length];
        if (!Convert.TryFromBase64String(value, buffer, out var written) || written == 0)
        {
            return false;
        }

        rowVersion = buffer[..written];
        return true;
    }
}
