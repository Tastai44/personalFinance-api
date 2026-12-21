using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Responses;

public sealed record AccountResponse(
    Guid Id,
    string Name,
    AccountType Type,
    string Currency,
    decimal OpeningBalance,
    decimal CurrentBalance,
    string? Description,
    bool IsArchived,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>AsOf is null when all transactions are counted.</summary>
public sealed record AccountBalanceResponse(Guid AccountId, string Currency, DateOnly? AsOf, decimal Balance);
