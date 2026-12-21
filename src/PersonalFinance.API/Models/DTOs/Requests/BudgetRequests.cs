namespace PersonalFinance.API.Models.DTOs.Requests;

public sealed record CreateBudgetRequest(Guid CategoryId, int Year, int Month, decimal Amount, string Currency);

/// <summary>Category and month are fixed: a budget for another month is another budget.</summary>
public sealed record UpdateBudgetRequest(decimal Amount, string Currency);

public sealed record CopyBudgetsRequest(int FromYear, int FromMonth, int ToYear, int ToMonth);

/// <summary>Query string of GET /api/budgets. Leave both out for every budget.</summary>
public sealed record BudgetQuery
{
    public int? Year { get; init; }

    /// <summary>1 to 12. Needs year.</summary>
    public int? Month { get; init; }
}
