using PersonalFinance.API.Models.Entities;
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
    DateTime UpdatedAt)
{
    public static AccountResponse FromEntity(Account account) => new(
        account.Id,
        account.Name,
        account.Type,
        account.Currency,
        account.OpeningBalance,
        // Phase 5 adds the sum of the account's transactions here.
        // With no transactions yet, the balance IS the opening balance.
        CurrentBalance: account.OpeningBalance,
        account.Description,
        account.IsArchived,
        account.CreatedAt,
        account.UpdatedAt);
}
