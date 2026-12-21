using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Requests;

/// <summary>
/// Body for creating and replacing an income or expense. There is no currency:
/// it always comes from the account, so the two can never disagree.
/// </summary>
public sealed record SaveTransactionRequest(
    Guid AccountId,
    Guid CategoryId,
    TransactionType? Type,
    decimal Amount,
    DateOnly TransactionDate,
    string? Description,
    string? Notes);

public sealed record SaveTransferRequest(
    Guid FromAccountId,
    Guid ToAccountId,
    decimal Amount,
    DateOnly TransactionDate,
    string? Description,
    string? Notes);

public enum TransactionSortBy { Date, Amount }

public enum SortDirection { Asc, Desc }

/// <summary>Query string of GET /api/transactions. Every filter is optional; they combine with AND.</summary>
public sealed record TransactionQuery
{
    public TransactionType? Type { get; init; }
    public Guid? AccountId { get; init; }
    public Guid? CategoryId { get; init; }
    public decimal? MinAmount { get; init; }
    public decimal? MaxAmount { get; init; }

    /// <summary>First date to include. Cannot be combined with year/month.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Last date to include. Cannot be combined with year/month.</summary>
    public DateOnly? To { get; init; }

    public int? Year { get; init; }

    /// <summary>1 to 12. Needs year.</summary>
    public int? Month { get; init; }

    /// <summary>Text to look for in the description and notes, ignoring case.</summary>
    public string? Search { get; init; }

    public TransactionSortBy SortBy { get; init; } = TransactionSortBy.Date;
    public SortDirection SortDir { get; init; } = SortDirection.Desc;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}
