using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Requests;

public sealed record CreateCategoryRequest(string Name, CategoryType? Type, string? Color, string? Icon);

/// <summary>There is no Type here: a category's type is fixed when it is created.</summary>
public sealed record UpdateCategoryRequest(string Name, string? Color, string? Icon);
