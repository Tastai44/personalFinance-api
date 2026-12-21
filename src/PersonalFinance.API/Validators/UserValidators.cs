using FluentValidation;
using PersonalFinance.API.Models.DTOs.Requests;

namespace PersonalFinance.API.Validators;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(r => r.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.BaseCurrency).CurrencyCode();
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(r => r.NewPassword).ValidNewPassword()
            .NotEqual(r => r.CurrentPassword)
            .WithMessage("The new password must be different from the current password.");
    }
}
