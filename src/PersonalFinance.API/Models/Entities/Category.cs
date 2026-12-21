using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.Entities;

public class Category : IAuditable
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; init; }

    public required string Name { get; set; }

    /// <summary>
    /// Fixed at creation (init). Turning "Groceries" into income later would
    /// silently rewrite the meaning of past transactions and budgets.
    /// </summary>
    public required CategoryType Type { get; init; }

    /// <summary>Display hint for a frontend, as #RRGGBB.</summary>
    public string? Color { get; set; }

    /// <summary>Display hint for a frontend: an icon name, e.g. "cart".</summary>
    public string? Icon { get; set; }

    /// <summary>True if we created it, not the user. Informational: users may edit defaults freely.</summary>
    public bool IsDefault { get; init; }

    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
