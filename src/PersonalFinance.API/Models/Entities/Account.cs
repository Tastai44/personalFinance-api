using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.Entities;

/// <summary>
/// A place where money lives. There is deliberately no CurrentBalance property:
/// the balance is calculated from OpeningBalance and the transactions, so it can never drift.
/// </summary>
public class Account : IAuditable
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; init; }

    public required string Name { get; set; }
    public AccountType Type { get; set; }

    /// <summary>ISO 4217 code, e.g. AUD.</summary>
    public required string Currency { get; set; }

    /// <summary>Balance before the first recorded transaction. Negative for existing debt.</summary>
    public decimal OpeningBalance { get; set; }

    public string? Description { get; set; }
    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
