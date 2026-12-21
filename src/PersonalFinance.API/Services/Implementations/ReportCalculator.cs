using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Implementations;

/// <summary>What the database returns per currency and month: already summed, never single transactions.</summary>
public sealed record MonthTotal(string Currency, int Year, int Month, decimal Income, decimal Expenses, int Count);

/// <summary>Report arithmetic without database code, so it can be unit tested.</summary>
public static class ReportCalculator
{
    /// <summary>Percentage with two decimals, or 0 when there is no total to compare with.</summary>
    public static decimal Percent(decimal part, decimal total) =>
        total == 0 ? 0 : Math.Round(part / total * 100, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// SQL only returns months that have transactions. A chart needs the empty ones too,
    /// so walk through every month of the range and fill the gaps with zeros.
    /// </summary>
    public static IReadOnlyList<CurrencyCashFlow> CashFlow(IEnumerable<MonthTotal> totals, DateOnly from, DateOnly to) =>
        totals
            .GroupBy(t => t.Currency)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var byMonth = g.ToDictionary(t => (t.Year, t.Month));
                var months = new List<MonthCashFlow>();

                for (var month = new DateOnly(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
                {
                    var total = byMonth.GetValueOrDefault((month.Year, month.Month));
                    var (income, expenses) = (total?.Income ?? 0, total?.Expenses ?? 0);
                    months.Add(new MonthCashFlow(month.Year, month.Month, income, expenses, income - expenses));
                }

                var (totalIncome, totalExpenses) = (g.Sum(t => t.Income), g.Sum(t => t.Expenses));
                return new CurrencyCashFlow(g.Key, totalIncome, totalExpenses, totalIncome - totalExpenses, months);
            })
            .ToList();

    public static CurrencyTrend Trend(CurrencyCashFlow cashFlow)
    {
        var months = cashFlow.Months.Select((month, index) =>
        {
            if (index == 0)
            {
                return new MonthTrend(month.Year, month.Month, month.Expenses, null, null);
            }

            var previous = cashFlow.Months[index - 1].Expenses;
            var change = month.Expenses - previous;

            // From 0 to anything is not a percentage. Null says so; 0% or 100% would be wrong.
            return new MonthTrend(
                month.Year, month.Month, month.Expenses, change, previous == 0 ? null : Percent(change, previous));
        }).ToList();

        var average = Math.Round(cashFlow.TotalExpenses / months.Count, 2, MidpointRounding.AwayFromZero);
        return new CurrencyTrend(cashFlow.Currency, average, months);
    }
}
