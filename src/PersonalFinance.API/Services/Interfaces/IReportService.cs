using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Interfaces;

/// <summary>Read-only summaries of the current user's data.</summary>
public interface IReportService
{
    Task<MonthlySummaryResponse> GetMonthlySummaryAsync(int year, int month, CancellationToken cancellationToken);
    Task<CategorySpendingResponse> GetCategorySpendingAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<CashFlowResponse> GetCashFlowAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<SpendingTrendsResponse> GetTrendsAsync(TrendsQuery query, CancellationToken cancellationToken);
    Task<AccountBalancesResponse> GetAccountBalancesAsync(CancellationToken cancellationToken);
    Task<BudgetPerformanceResponse> GetBudgetPerformanceAsync(int year, int month, CancellationToken cancellationToken);
}
