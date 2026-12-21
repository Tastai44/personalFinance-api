using FluentValidation;
using PersonalFinance.API.Models.DTOs.Requests;

namespace PersonalFinance.API.Validators;

public sealed class CreateBudgetRequestValidator : AbstractValidator<CreateBudgetRequest>
{
    public CreateBudgetRequestValidator()
    {
        RuleFor(r => r.CategoryId).NotEmpty();
        RuleFor(r => r.Year).InclusiveBetween(1900, 9998);
        RuleFor(r => r.Month).InclusiveBetween(1, 12);
        RuleFor(r => r.Amount).MoneyAmount();
        RuleFor(r => r.Currency).CurrencyCode();
    }
}

public sealed class UpdateBudgetRequestValidator : AbstractValidator<UpdateBudgetRequest>
{
    public UpdateBudgetRequestValidator()
    {
        RuleFor(r => r.Amount).MoneyAmount();
        RuleFor(r => r.Currency).CurrencyCode();
    }
}

public sealed class CopyBudgetsRequestValidator : AbstractValidator<CopyBudgetsRequest>
{
    public CopyBudgetsRequestValidator()
    {
        RuleFor(r => r.FromYear).InclusiveBetween(1900, 9998);
        RuleFor(r => r.FromMonth).InclusiveBetween(1, 12);
        RuleFor(r => r.ToYear).InclusiveBetween(1900, 9998);
        RuleFor(r => r.ToMonth).InclusiveBetween(1, 12)
            .Must((r, _) => (r.FromYear, r.FromMonth) != (r.ToYear, r.ToMonth))
            .WithMessage("Choose a valid month that is different from the month you copy from.");
    }
}

public sealed class BudgetQueryValidator : AbstractValidator<BudgetQuery>
{
    public BudgetQueryValidator()
    {
        RuleFor(q => q.Year).InclusiveBetween(1900, 9998);
        RuleFor(q => q.Month).InclusiveBetween(1, 12);
        RuleFor(q => q.Month).Null().When(q => q.Year is null).WithMessage("Month needs a year.");
    }
}
