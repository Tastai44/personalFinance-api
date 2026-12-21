using FluentValidation;
using PersonalFinance.API.Models.DTOs.Requests;

namespace PersonalFinance.API.Validators;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(50);
        RuleFor(r => r.Type).NotNull().IsInEnum();
        RuleFor(r => r.Color).HexColor();
        RuleFor(r => r.Icon).MaximumLength(50);
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(50);
        RuleFor(r => r.Color).HexColor();
        RuleFor(r => r.Icon).MaximumLength(50);
    }
}
