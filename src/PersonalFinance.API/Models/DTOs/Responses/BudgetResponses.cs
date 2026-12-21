using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Responses;

public sealed record BudgetResponse(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    int Year,
    int Month,
    decimal Amount,
    string Currency,
    decimal Spent,
    decimal Remaining,
    decimal UtilisationPercent,
    bool IsOverBudget,
    BudgetStatus Status)
{
    private const decimal WarningThreshold = 0.8m;

    /// <summary>All budget arithmetic is here, free of database code, so unit tests can cover it.</summary>
    public static BudgetResponse Create(
        Guid id, Guid categoryId, string categoryName, DateOnly periodStart, decimal amount, string currency, decimal spent)
    {
        // Decided from the exact amounts, not the rounded percentage:
        // 100.001% shows as 100 but is still over budget.
        var status = spent > amount ? BudgetStatus.Exceeded
            : spent >= amount * WarningThreshold ? BudgetStatus.Warning
            : BudgetStatus.OnTrack;

        return new BudgetResponse(
            id,
            categoryId,
            categoryName,
            periodStart.Year,
            periodStart.Month,
            amount,
            currency,
            spent,
            Remaining: amount - spent, // negative when overspent
            UtilisationPercent: Math.Round(spent / amount * 100, 2, MidpointRounding.AwayFromZero),
            IsOverBudget: status == BudgetStatus.Exceeded,
            status);
    }
}

/// <summary>Skipped: already budgeted in the target month, or the category is archived.</summary>
public sealed record CopyBudgetsResponse(IReadOnlyList<BudgetResponse> Created, int SkippedCount);
