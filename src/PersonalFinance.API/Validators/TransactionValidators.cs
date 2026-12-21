using FluentValidation;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Validators;

public sealed class SaveTransactionRequestValidator : AbstractValidator<SaveTransactionRequest>
{
    public SaveTransactionRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(r => r.AccountId).NotEmpty();
        RuleFor(r => r.CategoryId).NotEmpty();
        RuleFor(r => r.Type)
            .Must(type => type is TransactionType.Income or TransactionType.Expense)
            .WithMessage("Type must be Income or Expense. Use /api/transfers to move money between accounts.");
        RuleFor(r => r.Amount).MoneyAmount();
        RuleFor(r => r.TransactionDate).PastOrPresentDate(timeProvider);
        RuleFor(r => r.Description).MaximumLength(200);
        RuleFor(r => r.Notes).MaximumLength(2000);
    }
}

public sealed class SaveTransferRequestValidator : AbstractValidator<SaveTransferRequest>
{
    public SaveTransferRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(r => r.FromAccountId).NotEmpty();
        RuleFor(r => r.ToAccountId).NotEmpty()
            .NotEqual(r => r.FromAccountId)
            .WithMessage("A transfer needs two different accounts.");
        RuleFor(r => r.Amount).MoneyAmount();
        RuleFor(r => r.TransactionDate).PastOrPresentDate(timeProvider);
        RuleFor(r => r.Description).MaximumLength(200);
        RuleFor(r => r.Notes).MaximumLength(2000);
    }
}

public sealed class TransactionQueryValidator : AbstractValidator<TransactionQuery>
{
    public TransactionQueryValidator()
    {
        RuleFor(q => q.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Year).InclusiveBetween(1900, 9998);
        RuleFor(q => q.Month).InclusiveBetween(1, 12);

        RuleFor(q => q.Month).Null().When(q => q.Year is null)
            .WithMessage("Month needs a year.");
        RuleFor(q => q.Year).Null().When(q => q.From is not null || q.To is not null)
            .WithMessage("Use either year/month or from/to, not both.");
        RuleFor(q => q.From).LessThanOrEqualTo(q => q.To).When(q => q.From is not null && q.To is not null)
            .WithMessage("From must not be later than to.");
        RuleFor(q => q.MinAmount).LessThanOrEqualTo(q => q.MaxAmount)
            .When(q => q.MinAmount is not null && q.MaxAmount is not null)
            .WithMessage("MinAmount must not be greater than maxAmount.");
    }
}
