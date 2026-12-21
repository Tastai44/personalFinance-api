using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Requests;

/// <summary>
/// Body for creating and for replacing (PUT) an account.
/// There is no UserId: the owner always comes from the token.
/// Type is nullable so that leaving it out is an error rather than silently meaning "Cash",
/// the first enum value.
/// </summary>
public sealed record SaveAccountRequest(
    string Name,
    AccountType? Type,
    string Currency,
    decimal OpeningBalance,
    string? Description);
