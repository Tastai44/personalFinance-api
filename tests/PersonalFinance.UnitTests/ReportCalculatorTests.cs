using PersonalFinance.API.Services.Implementations;

namespace PersonalFinance.UnitTests;

public class ReportCalculatorTests
{
    private static readonly MonthTotal[] Totals =
    [
        new("THB", 2025, 1, 0m, 5m, 1),
        new("AUD", 2025, 1, 100m, 40m, 2),
        new("AUD", 2025, 3, 0m, 60m, 1)
    ];

    [Fact]
    public void CashFlow_FillsEmptyMonths_AndKeepsCurrenciesApart()
    {
        // Starts and ends mid-month, across a year boundary.
        var result = ReportCalculator.CashFlow(Totals, new DateOnly(2024, 12, 15), new DateOnly(2025, 3, 1));

        Assert.Equal(["AUD", "THB"], result.Select(c => c.Currency));
        Assert.Equal((100m, 100m, 0m), (result[0].TotalIncome, result[0].TotalExpenses, result[0].NetCashFlow));
        Assert.Equal([(2024, 12, 0m), (2025, 1, 60m), (2025, 2, 0m), (2025, 3, -60m)],
            result[0].Months.Select(m => (m.Year, m.Month, m.NetCashFlow)));
    }

    [Fact]
    public void Trend_ComparesWithPreviousMonth_WithoutDividingByZero()
    {
        var cashFlow = ReportCalculator.CashFlow(Totals, new DateOnly(2025, 1, 1), new DateOnly(2025, 3, 31))[0];

        var trend = ReportCalculator.Trend(cashFlow);

        Assert.Equal(33.33m, trend.AverageMonthlyExpenses);
        Assert.Equal([(40m, null, null), (0m, -40m, -100m), (60m, 60m, null)],
            trend.Months.Select(m => (m.Expenses, m.Change, m.ChangePercent)));
    }
}
