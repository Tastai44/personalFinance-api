using System.Net;
using System.Net.Http.Json;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.IntegrationTests.Infrastructure;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ReportsTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private readonly Dictionary<string, Guid> _categories = [];
    private Guid _everyday, _card, _thai;

    // June 2025, AUD: income 3000; expenses 1200 + 100 + 200 = 1500. THB: expenses 900.
    // Around it: a transfer in June, and transactions on 31 May and 1 July.
    public async Task InitializeAsync()
    {
        await _client.AuthenticateAsNewUserAsync();
        foreach (var category in await _client.GetAsync<List<CategoryResponse>>("/api/categories"))
        {
            _categories[category.Name] = category.Id;
        }

        _everyday = await _client.CreateAccountAsync("Everyday", 1000m);
        _card = await _client.CreateAccountAsync("Card", -50m);
        _thai = await _client.CreateAccountAsync("Thai", 1000m, "THB");

        await AddAsync(_everyday, "Salary", TransactionType.Income, 3000m, "2025-06-01");
        await AddAsync(_everyday, "Rent", TransactionType.Expense, 1200m, "2025-06-02", "June rent");
        await AddAsync(_everyday, "Groceries", TransactionType.Expense, 100m, "2025-06-10");
        await AddAsync(_card, "Groceries", TransactionType.Expense, 200m, "2025-06-30");
        await AddAsync(_thai, "Travel", TransactionType.Expense, 900m, "2025-06-15");
        await AddAsync(_everyday, "Rent", TransactionType.Expense, 5000m, "2025-05-31");
        await AddAsync(_everyday, "Salary", TransactionType.Income, 7m, "2025-07-01");
        var transfer = await _client.PostTransferAsync(_everyday, _card, 9999m, new DateOnly(2025, 6, 20));
        Assert.Equal(HttpStatusCode.Created, transfer.StatusCode);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task AddAsync(
        Guid account, string category, TransactionType type, decimal amount, string date, string? description = null) =>
        await (await _client.PostTransactionAsync(new SaveTransactionRequest(
            account, _categories[category], type, amount, DateOnly.Parse(date), description, null)))
            .ReadAsync<TransactionResponse>(HttpStatusCode.Created);

    [Fact]
    public async Task MonthlySummary_IsCorrectPerCurrency_AndIgnoresTransfers()
    {
        var report = await _client.GetAsync<MonthlySummaryResponse>("/api/reports/monthly-summary?year=2025&month=6");

        Assert.Equal(["AUD", "THB"], report.Currencies.Select(c => c.Currency));
        var aud = report.Currencies[0];
        Assert.Equal((3000m, 1500m, 1500m, 4), (aud.TotalIncome, aud.TotalExpenses, aud.NetCashFlow, aud.TransactionCount));
        Assert.Equal((1200m, "Rent", "June rent"),
            (aud.HighestExpense!.Amount, aud.HighestExpense.CategoryName, aud.HighestExpense.Description));
        Assert.Equal(("Groceries", 2), (aud.MostUsedExpenseCategory!.CategoryName, aud.MostUsedExpenseCategory.TransactionCount));

        var thb = report.Currencies[1];
        Assert.Equal((0m, 900m, -900m, 900m), (thb.TotalIncome, thb.TotalExpenses, thb.NetCashFlow, thb.HighestExpense!.Amount));
    }

    [Fact]
    public async Task MonthlySummary_WithOnlyIncomeOrNothing_HasNoExpenseDetails()
    {
        var july = await _client.GetAsync<MonthlySummaryResponse>("/api/reports/monthly-summary?year=2025&month=7");
        Assert.Equal((7m, null, null),
            (july.Currencies.Single().TotalIncome, july.Currencies.Single().HighestExpense, july.Currencies.Single().MostUsedExpenseCategory));

        Assert.Empty((await _client.GetAsync<MonthlySummaryResponse>("/api/reports/monthly-summary?year=2020&month=1")).Currencies);
    }

    [Fact]
    public async Task CategorySpending_ShowsShareOfTotal_LargestFirst()
    {
        var report = await _client.GetAsync<CategorySpendingResponse>(
            "/api/reports/category-spending?from=2025-06-01&to=2025-06-30");

        var aud = report.Currencies[0];
        Assert.Equal(1500m, aud.TotalExpenses);
        Assert.Equal([("Rent", 1200m, 80m, 1), ("Groceries", 300m, 20m, 2)],
            aud.Categories.Select(c => (c.CategoryName, c.Amount, c.PercentageOfTotal, c.TransactionCount)));
    }

    [Fact]
    public async Task YearlySummary_HasTwelveMonths_AndMatchesTheRangeReport()
    {
        var year = await _client.GetAsync<CashFlowResponse>("/api/reports/yearly-summary?year=2025");

        var aud = year.Currencies[0];
        Assert.Equal((3007m, 6500m, -3493m), (aud.TotalIncome, aud.TotalExpenses, aud.NetCashFlow));
        Assert.Equal(Enumerable.Range(1, 12), aud.Months.Select(m => m.Month));
        Assert.Equal([0m, -5000m, 1500m, 7m, 0m], aud.Months.Skip(3).Take(5).Select(m => m.NetCashFlow));

        // A range that starts mid-month counts only the days inside it.
        var range = await _client.GetAsync<CashFlowResponse>("/api/reports/income-vs-expenses?from=2025-06-10&to=2025-07-01");
        Assert.Equal([(6, 0m, 300m), (7, 7m, 0m)], range.Currencies[0].Months.Select(m => (m.Month, m.Income, m.Expenses)));
    }

    [Fact]
    public async Task Trends_EndWithTheCurrentMonth()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        await AddAsync(_everyday, "Rent", TransactionType.Expense, 100m, monthStart.AddMonths(-1).ToString("O"));
        await AddAsync(_everyday, "Rent", TransactionType.Expense, 150m, monthStart.ToString("O"));

        var report = await _client.GetAsync<SpendingTrendsResponse>("/api/reports/trends?months=2");

        var months = report.Currencies.Single(c => c.Currency == "AUD").Months;
        Assert.Equal([(100m, null, null), (150m, 50m, 50m)], months.Select(m => (m.Expenses, m.Change, m.ChangePercent)));
        Assert.Equal((today.Year, today.Month), (months[^1].Year, months[^1].Month));
    }

    [Fact]
    public async Task AccountBalances_SplitAssetsAndLiabilities_AndTransfersDoNotChangeNetWorth()
    {
        // Pay out more than Everyday holds, so it becomes a debt; archive it to check it still counts.
        await _client.PostAsync($"/api/accounts/{_everyday}/archive", null);

        var report = await _client.GetAsync<AccountBalancesResponse>("/api/reports/account-balances");

        // Everyday: 1000 + 3000 + 7 - 1200 - 100 - 5000 - 9999 = -12292. Card: -50 - 200 + 9999 = 9749.
        Assert.Equal(new CurrencyNetWorth("AUD", 9749m, 12292m, -2543m), report.Totals[0]);
        Assert.Equal(new CurrencyNetWorth("THB", 100m, 0m, 100m), report.Totals[1]);
        Assert.Equal((-12292m, true), report.Accounts.Where(a => a.Name == "Everyday").Select(a => (a.Balance, a.IsArchived)).Single());
    }

    [Fact]
    public async Task BudgetPerformance_AddsUpTheMonth()
    {
        foreach (var (name, amount) in new[] { ("Rent", 1200m), ("Groceries", 200m), ("Travel", 600m) })
        {
            var response = await _client.PostAsJsonAsync(
                "/api/budgets", new CreateBudgetRequest(_categories[name], 2025, 6, amount, "AUD"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var report = await _client.GetAsync<BudgetPerformanceResponse>("/api/reports/budget-performance?year=2025&month=6");

        // Rent 1200/1200 warning, Groceries 300/200 exceeded, Travel 0/600 (its spending is in THB).
        Assert.Equal(new CurrencyBudgetPerformance("AUD", 2000m, 1500m, 500m, 75m, 1, 1, 1), report.Totals.Single());
        Assert.Equal(3, report.Budgets.Count);
    }

    [Theory]
    [InlineData("monthly-summary")]
    [InlineData("monthly-summary?year=2025&month=13")]
    [InlineData("yearly-summary")]
    [InlineData("category-spending?from=2025-01-01")]
    [InlineData("category-spending?from=2025-02-01&to=2025-01-01")]
    [InlineData("income-vs-expenses?from=1900-01-01&to=2025-01-01")]
    [InlineData("trends?months=1")]
    [InlineData("budget-performance?year=2025")]
    public async Task InvalidQuery_Returns400(string path) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"/api/reports/{path}")).StatusCode);

    [Fact]
    public async Task AnotherUser_GetsEmptyReports_AndAnonymousGets401()
    {
        var other = factory.CreateClient();
        await other.AuthenticateAsNewUserAsync();

        Assert.Empty((await other.GetAsync<MonthlySummaryResponse>("/api/reports/monthly-summary?year=2025&month=6")).Currencies);
        Assert.Empty((await other.GetAsync<CategorySpendingResponse>("/api/reports/category-spending?from=2025-01-01&to=2025-12-31")).Currencies);
        Assert.Empty((await other.GetAsync<CashFlowResponse>("/api/reports/yearly-summary?year=2025")).Currencies);
        Assert.Empty((await other.GetAsync<AccountBalancesResponse>("/api/reports/account-balances")).Accounts);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().GetAsync("/api/reports/account-balances")).StatusCode);
    }
}
