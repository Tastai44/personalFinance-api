namespace PersonalFinance.API.Models.Entities;

/// <summary>
/// A spending limit for one expense category in one month. Only the limit is stored:
/// what was spent is calculated from the transactions, so it is always up to date.
/// </summary>
public class Budget : IAuditable
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; init; }

    public Guid CategoryId { get; init; }
    public Category Category { get; init; } = null!;

    /// <summary>First day of the month, e.g. 2026-12-01.</summary>
    public DateOnly PeriodStart { get; init; }

    public decimal Amount { get; set; }

    /// <summary>Only spending in this currency counts against the budget.</summary>
    public required string Currency { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
