using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Interfaces;

/// <summary>
/// Reads all transactions, including transfer legs, but writes only income and expenses.
/// Every method works only on data owned by the current user.
/// </summary>
public interface ITransactionService
{
    Task<PagedResponse<TransactionResponse>> GetPageAsync(TransactionQuery query, CancellationToken cancellationToken);
    Task<TransactionResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<TransactionResponse> CreateAsync(SaveTransactionRequest request, CancellationToken cancellationToken);
    Task<TransactionResponse> UpdateAsync(Guid id, SaveTransactionRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
