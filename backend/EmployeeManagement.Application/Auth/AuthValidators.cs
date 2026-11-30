using FluentValidation;

namespace EmployeeManagement.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.UserNameOrEmail).NotEmpty().WithMessage("User name or email is required.").MaximumLength(256);
        RuleFor(r => r.Password).NotEmpty().WithMessage("Password is required.").MaximumLength(128);
    }
}

/// <summary>Mirrors the Identity password policy so the UI gets field-level messages (PLAN §8 S1).</summary>
public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public const int MinimumLength = 8;
    public const int MaximumLength = 128;

    public ChangePasswordRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.CurrentPassword).NotEmpty().WithMessage("Current password is required.");

        RuleFor(r => r.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(MinimumLength).WithMessage($"New password must be at least {MinimumLength} characters.")
            .MaximumLength(MaximumLength)
            .Must(p => p.Any(char.IsUpper)).WithMessage("New password must contain an upper-case letter.")
            .Must(p => p.Any(char.IsLower)).WithMessage("New password must contain a lower-case letter.")
            .Must(p => p.Any(char.IsDigit)).WithMessage("New password must contain a digit.")
            .Must(p => p.Any(c => !char.IsLetterOrDigit(c))).WithMessage("New password must contain a symbol.")
            .NotEqual(r => r.CurrentPassword).WithMessage("New password must be different from the current password.");
    }
}
