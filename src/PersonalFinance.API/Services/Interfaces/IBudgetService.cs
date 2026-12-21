using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Interfaces;

/// <summary>Every method works only on budgets owned by the current user.</summary>
public interface IBudgetService
{
    Task<IReadOnlyList<BudgetResponse>> GetAllAsync(BudgetQuery query, CancellationToken cancellationToken);
    Task<BudgetResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<BudgetResponse> CreateAsync(CreateBudgetRequest request, CancellationToken cancellationToken);
    Task<BudgetResponse> UpdateAsync(Guid id, UpdateBudgetRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<CopyBudgetsResponse> CopyAsync(CopyBudgetsRequest request, CancellationToken cancellationToken);
}
