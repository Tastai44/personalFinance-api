using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Interfaces;

/// <summary>Creates, edits and deletes both legs of a transfer together.</summary>
public interface ITransferService
{
    Task<TransferResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<TransferResponse> CreateAsync(SaveTransferRequest request, CancellationToken cancellationToken);
    Task<TransferResponse> UpdateAsync(Guid id, SaveTransferRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
