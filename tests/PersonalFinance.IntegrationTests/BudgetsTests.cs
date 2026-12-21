using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.IntegrationTests.Infrastructure;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BudgetsTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private Guid _account, _groceries, _rent;

    public async Task InitializeAsync()
    {
        await _client.AuthenticateAsNewUserAsync();
        _account = await _client.CreateAccountAsync("Everyday", 1000m);
        _groceries = await _client.CategoryIdAsync("Groceries");
        _rent = await _client.CategoryIdAsync("Rent");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> PostAsync(Guid category, decimal amount = 500m, int month = 6, string currency = "AUD") =>
        _client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(category, 2025, month, amount, currency));

    private async Task<BudgetResponse> CreateAsync(Guid category, decimal amount = 500m, int month = 6) =>
        await (await PostAsync(category, amount, month)).ReadAsync<BudgetResponse>(HttpStatusCode.Created);

    private async Task<TransactionResponse> SpendAsync(decimal amount, string date, Guid? category = null, Guid? account = null) =>
        await (await _client.PostTransactionAsync(new SaveTransactionRequest(
            account ?? _account, category ?? _groceries, TransactionType.Expense, amount, DateOnly.Parse(date), null, null)))
            .ReadAsync<TransactionResponse>(HttpStatusCode.Created);

    private Task<BudgetResponse> GetAsync(Guid id) => _client.GetAsync<BudgetResponse>($"/api/budgets/{id}");

    private Task<List<BudgetResponse>> ListAsync(string query = "") =>
        _client.GetAsync<List<BudgetResponse>>($"/api/budgets{query}");

    private Task<HttpResponseMessage> CopyAsync(int fromMonth, int toMonth) =>
        _client.PostAsJsonAsync("/api/budgets/copy", new CopyBudgetsRequest(2025, fromMonth, 2025, toMonth));

    [Fact]
    public async Task Spending_CountsOnlyThisCategoryMonthAndCurrency()
    {
        await SpendAsync(100m, "2025-06-01"); // before the budget exists, first day
        var response = await PostAsync(_groceries);
        await SpendAsync(50m, "2025-06-30"); // last day

        await SpendAsync(1m, "2025-05-31");
        await SpendAsync(2m, "2025-07-01");
        await SpendAsync(4m, "2025-06-15", category: _rent);
        await SpendAsync(8m, "2025-06-15", account: await _client.CreateAccountAsync("Thai", currency: "THB"));
        await _client.PostTransferAsync(_account, await _client.CreateAccountAsync("Savings"), 16m, new DateOnly(2025, 6, 15));

        var budget = await _client.GetAsync<BudgetResponse>(response.Headers.Location!.ToString());
        Assert.Equal((150m, 350m, 30m, BudgetStatus.OnTrack), (budget.Spent, budget.Remaining, budget.UtilisationPercent, budget.Status));
    }

    [Fact]
    public async Task Spending_FollowsEditedAndDeletedTransactions_IncludingOverspending()
    {
        var id = (await CreateAsync(_groceries, 100m)).Id;
        var transaction = await SpendAsync(90m, "2025-06-10");
        Assert.Equal(BudgetStatus.Warning, (await GetAsync(id)).Status);

        await _client.PutAsJsonAsync($"/api/transactions/{transaction.Id}", new SaveTransactionRequest(
            _account, _groceries, TransactionType.Expense, 125m, new DateOnly(2025, 6, 10), null, null), TestJson.Options);
        var over = await GetAsync(id);
        Assert.Equal((125m, -25m, 125m, true, BudgetStatus.Exceeded),
            (over.Spent, over.Remaining, over.UtilisationPercent, over.IsOverBudget, over.Status));

        await _client.DeleteAsync($"/api/transactions/{transaction.Id}");
        Assert.Equal((0m, BudgetStatus.OnTrack), ((await GetAsync(id)).Spent, (await GetAsync(id)).Status));
    }

    [Fact]
    public async Task Create_InvalidBudgets_AreRejected()
    {
        var empty = await (await _client.PostAsJsonAsync("/api/budgets", new { }))
            .ReadAsync<ValidationProblemDetails>(HttpStatusCode.BadRequest);
        Assert.Equal(["amount", "categoryId", "currency", "month", "year"], empty.Errors.Keys.Order());

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(await _client.CategoryIdAsync("Salary"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(Guid.NewGuid())).StatusCode);

        await _client.PostAsync($"/api/categories/{_rent}/archive", null);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_rent)).StatusCode);
    }

    [Fact]
    public async Task OneBudgetPerCategoryAndMonth_AndEachMonthCanDiffer()
    {
        await CreateAsync(_groceries, 500m, month: 6);

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(_groceries, 1m, month: 6)).StatusCode);
        await CreateAsync(_groceries, 700m, month: 7);

        Assert.Equal([500m, 700m], (await ListAsync("?year=2025")).Select(b => b.Amount));
        Assert.Equal([700m], (await ListAsync("?year=2025&month=7")).Select(b => b.Amount));
        Assert.Equal(2, (await ListAsync()).Count);
        Assert.Empty(await ListAsync("?year=2024"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/budgets?month=7")).StatusCode);
    }

    [Fact]
    public async Task UpdateAndDelete_Work_AndABudgetedCategoryCannotBeDeleted()
    {
        var url = $"/api/budgets/{(await CreateAsync(_groceries)).Id}";

        var updated = await (await _client.PutAsJsonAsync(url, new UpdateBudgetRequest(250m, "THB"))).ReadAsync<BudgetResponse>();
        Assert.Equal((250m, "THB", 6), (updated.Amount, updated.Currency, updated.Month));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync(url, new UpdateBudgetRequest(0m, "THB"))).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/categories/{_groceries}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/categories/{_groceries}")).StatusCode);
    }

    [Fact]
    public async Task Copy_FillsGaps_WithoutOverwritingOrUsingArchivedCategories()
    {
        var travel = await _client.CategoryIdAsync("Travel");
        await CreateAsync(_groceries, 500m);
        await CreateAsync(_rent, 1200m);
        await CreateAsync(travel, 300m);
        await CreateAsync(_groceries, 999m, month: 7);
        await _client.PostAsync($"/api/categories/{travel}/archive", null);

        var result = await (await CopyAsync(6, 7)).ReadAsync<CopyBudgetsResponse>();

        Assert.Equal(("Rent", 1200m, 7), (result.Created.Single().CategoryName, result.Created.Single().Amount, result.Created.Single().Month));
        Assert.Equal(2, result.SkippedCount);
        Assert.Equal([999m, 1200m], (await ListAsync("?year=2025&month=7")).Select(b => b.Amount));

        var again = await (await CopyAsync(6, 7)).ReadAsync<CopyBudgetsResponse>();
        Assert.Equal((0, 3), (again.Created.Count, again.SkippedCount));
        Assert.Equal(HttpStatusCode.NotFound, (await CopyAsync(1, 2)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CopyAsync(6, 6)).StatusCode);
    }

    [Fact]
    public async Task AnotherUser_CannotSeeOrUseMyBudgets()
    {
        var mine = await CreateAsync(_groceries);
        var url = $"/api/budgets/{mine.Id}";
        var attacker = factory.CreateClient();
        await attacker.AuthenticateAsNewUserAsync();

        HttpResponseMessage[] attempts =
        [
            await attacker.GetAsync(url),
            await attacker.PutAsJsonAsync(url, new UpdateBudgetRequest(1m, "AUD")),
            await attacker.DeleteAsync(url),
            await attacker.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(_groceries, 2025, 8, 1m, "AUD")),
            await attacker.PostAsJsonAsync("/api/budgets/copy", new CopyBudgetsRequest(2025, 6, 2025, 8))
        ];

        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Empty(await attacker.GetAsync<List<BudgetResponse>>("/api/budgets"));
        Assert.Equal(mine, await GetAsync(mine.Id));
    }
}
