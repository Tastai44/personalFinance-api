using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Responses;

public sealed record TransactionResponse(
    Guid Id,
    TransactionType Type,
    Guid AccountId,
    string AccountName,
    Guid? CategoryId,
    string? CategoryName,
    decimal Amount,
    string Currency,
    DateOnly TransactionDate,
    string? Description,
    string? Notes,
    Guid? TransferId,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record TransferResponse(
    Guid Id,
    Guid FromAccountId,
    Guid ToAccountId,
    decimal Amount,
    string Currency,
    DateOnly TransactionDate,
    string? Description,
    string? Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
