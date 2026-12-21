using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Interfaces;

/// <summary>Every method works only on accounts owned by the current user.</summary>
public interface IAccountService
{
    Task<IReadOnlyList<AccountResponse>> GetAllAsync(bool includeArchived, CancellationToken cancellationToken);
    Task<AccountResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<AccountBalanceResponse> GetBalanceAsync(Guid id, DateOnly? asOf, CancellationToken cancellationToken);
    Task<AccountResponse> CreateAsync(SaveAccountRequest request, CancellationToken cancellationToken);
    Task<AccountResponse> UpdateAsync(Guid id, SaveAccountRequest request, CancellationToken cancellationToken);
    Task SetArchivedAsync(Guid id, bool isArchived, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
