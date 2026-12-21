using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Responses;

public sealed record CategoryResponse(
    Guid Id,
    string Name,
    CategoryType Type,
    string? Color,
    string? Icon,
    bool IsDefault,
    bool IsArchived)
{
    public static CategoryResponse FromEntity(Category category) => new(
        category.Id,
        category.Name,
        category.Type,
        category.Color,
        category.Icon,
        category.IsDefault,
        category.IsArchived);
}
