using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.DTOs.Responses;

// Every report has one section per currency. Adding 100 AUD to 100 THB would give a
// number that means nothing. Transfers are never counted as income or expenses.

public sealed record MonthlySummaryResponse(int Year, int Month, IReadOnlyList<CurrencySummary> Currencies);

/// <summary>TransactionCount covers income and expenses, not transfers.</summary>
public sealed record CurrencySummary(
    string Currency,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal NetCashFlow,
    int TransactionCount,
    HighestExpense? HighestExpense,
    MostUsedCategory? MostUsedExpenseCategory);

public sealed record HighestExpense(
    Guid TransactionId, decimal Amount, string CategoryName, string? Description, DateOnly TransactionDate);

public sealed record MostUsedCategory(Guid CategoryId, string CategoryName, int TransactionCount);

public sealed record CategorySpendingResponse(DateOnly From, DateOnly To, IReadOnlyList<CurrencyCategorySpending> Currencies);

public sealed record CurrencyCategorySpending(
    string Currency, decimal TotalExpenses, IReadOnlyList<CategorySpending> Categories);

public sealed record CategorySpending(
    Guid CategoryId, string CategoryName, decimal Amount, decimal PercentageOfTotal, int TransactionCount);

/// <summary>Income versus expenses per month. Months without transactions are included as zeros.</summary>
public sealed record CashFlowResponse(DateOnly From, DateOnly To, IReadOnlyList<CurrencyCashFlow> Currencies);

public sealed record CurrencyCashFlow(
    string Currency,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal NetCashFlow,
    IReadOnlyList<MonthCashFlow> Months);

public sealed record MonthCashFlow(int Year, int Month, decimal Income, decimal Expenses, decimal NetCashFlow);

public sealed record SpendingTrendsResponse(IReadOnlyList<CurrencyTrend> Currencies);

public sealed record CurrencyTrend(string Currency, decimal AverageMonthlyExpenses, IReadOnlyList<MonthTrend> Months);

/// <summary>
/// Change is against the previous month: null for the first month shown.
/// ChangePercent is also null when the previous month had no expenses.
/// </summary>
public sealed record MonthTrend(int Year, int Month, decimal Expenses, decimal? Change, decimal? ChangePercent);

public sealed record AccountBalancesResponse(
    IReadOnlyList<CurrencyNetWorth> Totals, IReadOnlyList<AccountBalanceItem> Accounts);

/// <summary>Assets: sum of positive balances. Liabilities: sum of negative balances, shown as a positive number.</summary>
public sealed record CurrencyNetWorth(string Currency, decimal Assets, decimal Liabilities, decimal NetWorth);

public sealed record AccountBalanceItem(
    Guid AccountId, string Name, AccountType Type, string Currency, decimal Balance, bool IsArchived);

public sealed record BudgetPerformanceResponse(
    int Year, int Month, IReadOnlyList<CurrencyBudgetPerformance> Totals, IReadOnlyList<BudgetResponse> Budgets);

/// <summary>TotalSpent covers only categories that have a budget.</summary>
public sealed record CurrencyBudgetPerformance(
    string Currency,
    decimal TotalBudgeted,
    decimal TotalSpent,
    decimal TotalRemaining,
    decimal UtilisationPercent,
    int OnTrackCount,
    int WarningCount,
    int ExceededCount);
