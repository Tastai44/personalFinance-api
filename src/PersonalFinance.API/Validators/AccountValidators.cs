using FluentValidation;
using PersonalFinance.API.Models.DTOs.Requests;

namespace PersonalFinance.API.Validators;

public sealed class SaveAccountRequestValidator : AbstractValidator<SaveAccountRequest>
{
    public SaveAccountRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Type).NotNull().IsInEnum();
        RuleFor(r => r.Currency).CurrencyCode();

        // Matches numeric(19,4). Postgres would silently round extra decimals and
        // return an error for too many digits, so reject both with a clear 400.
        // Negative values are fine: a credit card can start with debt.
        RuleFor(r => r.OpeningBalance).PrecisionScale(19, 4, ignoreTrailingZeros: true);

        RuleFor(r => r.Description).MaximumLength(500);
    }
}
