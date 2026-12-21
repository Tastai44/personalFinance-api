using System.Globalization;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.UnitTests;

public class BudgetResponseTests
{
    // Decimals are not allowed in attributes, so the amounts are passed as text.
    [Theory]
    [InlineData("500", "0", "500", "0", BudgetStatus.OnTrack)]
    [InlineData("500", "399.99", "100.01", "80", BudgetStatus.OnTrack)] // shows 80% after rounding, but is below it
    [InlineData("500", "400", "100", "80", BudgetStatus.Warning)]
    [InlineData("500", "500", "0", "100", BudgetStatus.Warning)]
    [InlineData("500", "500.01", "-0.01", "100", BudgetStatus.Exceeded)] // shows 100%, but is over
    [InlineData("150", "200", "-50", "133.33", BudgetStatus.Exceeded)]
    public void Create_CalculatesRemainingPercentageAndStatus(
        string amount, string spent, string remaining, string percent, BudgetStatus status)
    {
        var budget = BudgetResponse.Create(
            Guid.NewGuid(), Guid.NewGuid(), "Groceries", new DateOnly(2025, 6, 1), Parse(amount), "AUD", Parse(spent));

        Assert.Equal(
            (Parse(remaining), Parse(percent), status, status == BudgetStatus.Exceeded),
            (budget.Remaining, budget.UtilisationPercent, budget.Status, budget.IsOverBudget));
        Assert.Equal((2025, 6), (budget.Year, budget.Month));
    }

    private static decimal Parse(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
}
