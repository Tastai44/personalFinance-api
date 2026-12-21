using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.Entities;

/// <summary>
/// One effect on one account. A transfer is two rows, TransferOut and TransferIn,
/// that share a TransferGroupId.
/// </summary>
public class Transaction : IAuditable
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; init; }

    public Guid AccountId { get; set; }
    public Account Account { get; init; } = null!;

    /// <summary>Null for transfers, required for everything else.</summary>
    public Guid? CategoryId { get; set; }
    public Category? Category { get; init; }

    public required TransactionType Type { get; set; }

    /// <summary>Always greater than zero.</summary>
    public decimal Amount { get; set; }

    /// <summary>Copied from the account, never taken from the client.</summary>
    public required string Currency { get; set; }

    /// <summary>A calendar date without time or zone, so its month is never ambiguous.</summary>
    public DateOnly TransactionDate { get; set; }

    public string? Description { get; set; }
    public string? Notes { get; set; }

    public Guid? TransferGroupId { get; init; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Postgres's hidden xmin column, which changes on every update. EF adds it to the WHERE
    /// clause, so of two simultaneous edits the second fails (409) instead of mixing with the first.
    /// </summary>
    public uint Version { get; init; }
}
