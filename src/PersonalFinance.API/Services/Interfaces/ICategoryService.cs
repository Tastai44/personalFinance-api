using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Services.Interfaces;

/// <summary>Every method works only on categories owned by the current user.</summary>
public interface ICategoryService
{
    Task<IReadOnlyList<CategoryResponse>> GetAllAsync(CategoryType? type, bool includeArchived, CancellationToken cancellationToken);
    Task<CategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken);
    Task<CategoryResponse> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken);
    Task SetArchivedAsync(Guid id, bool isArchived, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
