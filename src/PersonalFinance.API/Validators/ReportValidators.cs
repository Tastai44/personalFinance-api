using FluentValidation;
using PersonalFinance.API.Models.DTOs.Requests;

namespace PersonalFinance.API.Validators;

public sealed class MonthQueryValidator : AbstractValidator<MonthQuery>
{
    public MonthQueryValidator()
    {
        RuleFor(q => q.Year).NotNull().InclusiveBetween(1900, 9998);
        RuleFor(q => q.Month).NotNull().InclusiveBetween(1, 12);
    }
}

public sealed class YearQueryValidator : AbstractValidator<YearQuery>
{
    public YearQueryValidator()
    {
        RuleFor(q => q.Year).NotNull().InclusiveBetween(1900, 9998);
    }
}

public sealed class DateRangeQueryValidator : AbstractValidator<DateRangeQuery>
{
    public DateRangeQueryValidator()
    {
        RuleFor(q => q.From).NotNull();
        RuleFor(q => q.To).NotNull();
        RuleFor(q => q.From).LessThanOrEqualTo(q => q.To).When(q => q.From is not null && q.To is not null)
            .WithMessage("From must not be later than to.");

        // Monthly reports return a row for every month, so an unlimited range could be huge.
        RuleFor(q => q.To)
            .Must((q, to) => to!.Value.DayNumber - q.From!.Value.DayNumber <= 3660)
            .When(q => q.From is not null && q.To is not null)
            .WithMessage("The range can be at most 10 years.");
    }
}

public sealed class TrendsQueryValidator : AbstractValidator<TrendsQuery>
{
    public TrendsQueryValidator()
    {
        RuleFor(q => q.Months).InclusiveBetween(2, 24);
    }
}
