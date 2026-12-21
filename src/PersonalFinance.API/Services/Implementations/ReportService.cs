using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class ReportService(
    ApplicationDbContext db,
    ICurrentUser currentUser,
    IAccountService accountService,
    IBudgetService budgetService,
    TimeProvider timeProvider) : IReportService
{
    public async Task<MonthlySummaryResponse> GetMonthlySummaryAsync(int year, int month, CancellationToken cancellationToken)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);

        var totals = await GetMonthTotalsAsync(from, to, cancellationToken);
        var categories = await GetCategoryTotalsAsync(from, to, cancellationToken);
        var highest = await GetHighestExpensesAsync(from, to, cancellationToken);

        var currencies = totals
            .OrderBy(t => t.Currency, StringComparer.Ordinal)
            .Select(t => new CurrencySummary(
                t.Currency,
                t.Income,
                t.Expenses,
                t.Income - t.Expenses,
                t.Count,
                highest.GetValueOrDefault(t.Currency),
                categories
                    .Where(c => c.Currency == t.Currency)
                    .OrderByDescending(c => c.Count)
                    .ThenByDescending(c => c.Amount) // equally often used: the one that cost more
                    .ThenBy(c => c.Name, StringComparer.Ordinal)
                    .Select(c => new MostUsedCategory(c.CategoryId, c.Name, c.Count))
                    .FirstOrDefault()))
            .ToList();

        return new MonthlySummaryResponse(year, month, currencies);
    }

    public async Task<CategorySpendingResponse> GetCategorySpendingAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var categories = await GetCategoryTotalsAsync(from, to, cancellationToken);

        var currencies = categories
            .GroupBy(c => c.Currency)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var total = g.Sum(c => c.Amount);
                return new CurrencyCategorySpending(
                    g.Key,
                    total,
                    g.OrderByDescending(c => c.Amount)
                        .ThenBy(c => c.Name, StringComparer.Ordinal)
                        .Select(c => new CategorySpending(
                            c.CategoryId, c.Name, c.Amount, ReportCalculator.Percent(c.Amount, total), c.Count))
                        .ToList());
            })
            .ToList();

        return new CategorySpendingResponse(from, to, currencies);
    }

    public async Task<CashFlowResponse> GetCashFlowAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var totals = await GetMonthTotalsAsync(from, to, cancellationToken);
        return new CashFlowResponse(from, to, ReportCalculator.CashFlow(totals, from, to));
    }

    public async Task<SpendingTrendsResponse> GetTrendsAsync(TrendsQuery query, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        var from = currentMonth.AddMonths(1 - query.Months);
        var to = currentMonth.AddMonths(1).AddDays(-1);

        var cashFlow = await GetCashFlowAsync(from, to, cancellationToken);
        return new SpendingTrendsResponse(cashFlow.Currencies.Select(ReportCalculator.Trend).ToList());
    }

    public async Task<AccountBalancesResponse> GetAccountBalancesAsync(CancellationToken cancellationToken)
    {
        // Archived accounts are included: money left in one still belongs to the user.
        var accounts = await accountService.GetAllAsync(includeArchived: true, cancellationToken);

        var totals = accounts
            .GroupBy(a => a.Currency)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CurrencyNetWorth(
                g.Key,
                Assets: g.Where(a => a.CurrentBalance > 0).Sum(a => a.CurrentBalance),
                Liabilities: -g.Where(a => a.CurrentBalance < 0).Sum(a => a.CurrentBalance),
                NetWorth: g.Sum(a => a.CurrentBalance)))
            .ToList();

        var items = accounts
            .Select(a => new AccountBalanceItem(a.Id, a.Name, a.Type, a.Currency, a.CurrentBalance, a.IsArchived))
            .ToList();

        return new AccountBalancesResponse(totals, items);
    }

    public async Task<BudgetPerformanceResponse> GetBudgetPerformanceAsync(
        int year, int month, CancellationToken cancellationToken)
    {
        var budgets = await budgetService.GetAllAsync(new BudgetQuery { Year = year, Month = month }, cancellationToken);

        var totals = budgets
            .GroupBy(b => b.Currency)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var (budgeted, spent) = (g.Sum(b => b.Amount), g.Sum(b => b.Spent));
                return new CurrencyBudgetPerformance(
                    g.Key,
                    budgeted,
                    spent,
                    budgeted - spent,
                    ReportCalculator.Percent(spent, budgeted),
                    g.Count(b => b.Status == BudgetStatus.OnTrack),
                    g.Count(b => b.Status == BudgetStatus.Warning),
                    g.Count(b => b.Status == BudgetStatus.Exceeded));
            })
            .ToList();

        return new BudgetPerformanceResponse(year, month, totals, budgets);
    }

    /// <summary>
    /// The starting point of every report query: this user's income and expenses in a period.
    /// Leaving transfers out HERE means no report can forget to.
    /// </summary>
    private IQueryable<Transaction> IncomeAndExpenses(DateOnly from, DateOnly to)
    {
        var userId = currentUser.UserId;
        return db.Transactions.Where(t =>
            t.UserId == userId
            && t.TransactionDate >= from
            && t.TransactionDate <= to
            && (t.Type == TransactionType.Income || t.Type == TransactionType.Expense));
    }

    // GROUP BY and SUM run in Postgres. Ten thousand transactions become at most
    // one row per currency and month before anything travels to the API.
    private Task<List<MonthTotal>> GetMonthTotalsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        IncomeAndExpenses(from, to)
            .GroupBy(t => new { t.Currency, t.TransactionDate.Year, t.TransactionDate.Month })
            .Select(g => new MonthTotal(
                g.Key.Currency,
                g.Key.Year,
                g.Key.Month,
                g.Sum(t => t.Type == TransactionType.Income ? t.Amount : 0),
                g.Sum(t => t.Type == TransactionType.Expense ? t.Amount : 0),
                g.Count()))
            .ToListAsync(cancellationToken);

    private sealed record CategoryTotal(string Currency, Guid CategoryId, string Name, decimal Amount, int Count);

    private Task<List<CategoryTotal>> GetCategoryTotalsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        IncomeAndExpenses(from, to)
            .Where(t => t.Type == TransactionType.Expense)
            .GroupBy(t => new { t.Currency, CategoryId = t.CategoryId!.Value, t.Category!.Name })
            .Select(g => new CategoryTotal(g.Key.Currency, g.Key.CategoryId, g.Key.Name, g.Sum(t => t.Amount), g.Count()))
            .ToListAsync(cancellationToken);

    /// <summary>The largest expense of each currency, in one query: "for each currency, take the top row".</summary>
    private async Task<Dictionary<string, HighestExpense>> GetHighestExpensesAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var expenses = IncomeAndExpenses(from, to).Where(t => t.Type == TransactionType.Expense);

        var rows = await expenses
            .Select(t => t.Currency)
            .Distinct()
            .SelectMany(currency => expenses
                .Where(t => t.Currency == currency)
                .OrderByDescending(t => t.Amount)
                .ThenByDescending(t => t.TransactionDate)
                .ThenByDescending(t => t.Id)
                .Take(1))
            .Select(t => new
            {
                t.Currency,
                Expense = new HighestExpense(t.Id, t.Amount, t.Category!.Name, t.Description, t.TransactionDate)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Currency, r => r.Expense);
    }
}
