using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinance.API.Data;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.IntegrationTests.Infrastructure;
using static PersonalFinance.IntegrationTests.Infrastructure.FinanceTestExtensions;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class TransactionsTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private Guid _userId, _account, _salary, _groceries, _rent;

    public async Task InitializeAsync()
    {
        _userId = (await _client.AuthenticateAsNewUserAsync()).User.Id;
        _account = await _client.CreateAccountAsync("Everyday", openingBalance: 1000m);
        _salary = await _client.CategoryIdAsync("Salary");
        _groceries = await _client.CategoryIdAsync("Groceries");
        _rent = await _client.CategoryIdAsync("Rent");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private SaveTransactionRequest Expense(decimal amount, DateOnly? date = null, string? description = null, string? notes = null) =>
        new(_account, _groceries, TransactionType.Expense, amount, date ?? DefaultDate, description, notes);

    private SaveTransactionRequest Income(decimal amount, DateOnly? date = null) =>
        new(_account, _salary, TransactionType.Income, amount, date ?? DefaultDate, null, null);

    private async Task<TransactionResponse> CreateAsync(SaveTransactionRequest request) =>
        await (await _client.PostTransactionAsync(request)).ReadAsync<TransactionResponse>(HttpStatusCode.Created);

    private Task<HttpResponseMessage> PutAsync(Guid id, SaveTransactionRequest request) =>
        _client.PutAsJsonAsync($"/api/transactions/{id}", request, TestJson.Options);

    private Task<PagedResponse<TransactionResponse>> ListAsync(string query) =>
        _client.GetAsync<PagedResponse<TransactionResponse>>($"/api/transactions?{query}");

    [Fact]
    public async Task IncomeAndExpense_AreStored_AndMoveTheBalance()
    {
        var income = await CreateAsync(Income(500.25m));
        var response = await _client.PostTransactionAsync(Expense(200m, description: "  Weekly shop ", notes: " "));

        var expense = await _client.GetAsync<TransactionResponse>(response.Headers.Location!.ToString());
        Assert.Equal(TransactionType.Income, income.Type);
        Assert.Equal(
            (200m, "AUD", "Everyday", "Groceries", "Weekly shop", null, DefaultDate),
            (expense.Amount, expense.Currency, expense.AccountName, expense.CategoryName, expense.Description, expense.Notes, expense.TransactionDate));
        Assert.Equal(1300.25m, await _client.BalanceAsync(_account));
        Assert.Equal(1300.25m, (await _client.GetAsync<List<AccountResponse>>("/api/accounts")).Single().CurrentBalance);
    }

    [Fact]
    public async Task UpdateAndDelete_AreReflectedInTheBalance()
    {
        var transaction = await CreateAsync(Expense(200m));
        var other = await _client.CreateAccountAsync("Travel", currency: "THB");

        // Expense on one account becomes income on another; the currency follows the account.
        var updated = await (await PutAsync(transaction.Id, Income(50m) with { AccountId = other })).ReadAsync<TransactionResponse>();
        Assert.Equal(("THB", "Travel", "Salary"), (updated.Currency, updated.AccountName, updated.CategoryName));
        Assert.Equal((1000m, 50m), (await _client.BalanceAsync(_account), await _client.BalanceAsync(other)));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/transactions/{transaction.Id}")).StatusCode);
        Assert.Equal(0m, await _client.BalanceAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/transactions/{transaction.Id}")).StatusCode);
    }

    [Fact]
    public async Task Balance_AsOf_CountsOnlyThatDayAndEarlier()
    {
        await CreateAsync(Expense(10m, new DateOnly(2025, 1, 31)));
        await CreateAsync(Expense(20m, new DateOnly(2025, 2, 1)));

        Assert.Equal(1000m, await _client.BalanceAsync(_account, "?asOf=2025-01-30"));
        Assert.Equal(990m, await _client.BalanceAsync(_account, "?asOf=2025-01-31"));
        Assert.Equal(970m, await _client.BalanceAsync(_account));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.23456")]
    public async Task Create_InvalidAmount_Returns400(string amount)
    {
        var response = await _client.PostTransactionAsync(Expense(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));

        Assert.Equal(["amount"], (await response.ReadAsync<ValidationProblemDetails>(HttpStatusCode.BadRequest)).Errors.Keys);
    }

    [Fact]
    public async Task Create_EmptyBodyOrFutureDateOrTransferType_Returns400()
    {
        var empty = await (await _client.PostAsJsonAsync("/api/transactions", new { }))
            .ReadAsync<ValidationProblemDetails>(HttpStatusCode.BadRequest);
        Assert.Equal(["accountId", "amount", "categoryId", "transactionDate", "type"], empty.Errors.Keys.Order());

        var future = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostTransactionAsync(Expense(1m, future))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostTransactionAsync(Expense(1m) with { Type = TransactionType.TransferOut })).StatusCode);
    }

    [Fact]
    public async Task CategoryMustMatchTheTransactionType()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostTransactionAsync(Expense(1m) with { CategoryId = _salary })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostTransactionAsync(Income(1m) with { CategoryId = _rent })).StatusCode);
    }

    [Fact]
    public async Task ArchivedAccountAndCategory_RejectNewRecords_ButOldOnesStayEditable()
    {
        var old = await CreateAsync(Expense(5m));
        await _client.PostAsync($"/api/categories/{_groceries}/archive", null);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostTransactionAsync(Expense(1m))).StatusCode);

        await _client.PostAsync($"/api/accounts/{_account}/archive", null);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostTransactionAsync(Income(1m))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(old.Id, Expense(6m))).StatusCode);
        Assert.Equal(994m, await _client.BalanceAsync(_account));
    }

    [Fact]
    public async Task UsedAccountAndCategory_CannotBeDeleted_AndCurrencyIsLocked()
    {
        var transaction = await CreateAsync(Expense(5m));
        Task<HttpResponseMessage> ChangeCurrency() => _client.PutAsJsonAsync(
            $"/api/accounts/{_account}", new SaveAccountRequest("Everyday", AccountType.Everyday, "THB", 1000m, null), TestJson.Options);

        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/accounts/{_account}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/categories/{_groceries}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ChangeCurrency()).StatusCode);

        await _client.DeleteAsync($"/api/transactions/{transaction.Id}");
        Assert.Equal(HttpStatusCode.OK, (await ChangeCurrency()).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/categories/{_groceries}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/accounts/{_account}")).StatusCode);
    }

    [Fact]
    public async Task List_AppliesEachFilter()
    {
        await CreateAsync(Expense(10m, new DateOnly(2024, 12, 31), "Bread"));
        await CreateAsync(Expense(20m, new DateOnly(2025, 1, 1), notes: "50% off bread"));
        await CreateAsync(Expense(30m, new DateOnly(2025, 1, 31), "500 plates") with { CategoryId = _rent });
        await CreateAsync(Income(40m, new DateOnly(2025, 2, 1)));
        var savings = await _client.CreateAccountAsync("Savings");
        await CreateAsync(Income(50m, new DateOnly(2025, 3, 1)) with { AccountId = savings });

        async Task Check(string query, params decimal[] expected) =>
            Assert.Equal(expected, (await ListAsync($"sortBy=amount&sortDir=asc&{query}")).Items.Select(t => t.Amount));

        await Check("", 10, 20, 30, 40, 50);
        await Check("type=Income", 40, 50);
        await Check($"accountId={savings}", 50);
        await Check($"categoryId={_rent}", 30);
        await Check("minAmount=20&maxAmount=40", 20, 30, 40);
        await Check("from=2025-01-01&to=2025-01-31", 20, 30);
        await Check("year=2025&month=1", 20, 30);
        await Check("year=2024", 10);
        await Check("search=BREAD", 10, 20);
        await Check("search=50%25", 20); // a literal %, not a wildcard
        await Check("type=Expense&year=2025&search=bread", 20);

        var history = await _client.GetAsync<PagedResponse<TransactionResponse>>($"/api/accounts/{savings}/transactions");
        Assert.Equal(50m, Assert.Single(history.Items).Amount);
    }

    [Fact]
    public async Task List_PagesAreStable_EvenWhenAllDatesAreEqual()
    {
        for (var i = 1; i <= 5; i++)
        {
            await CreateAsync(Expense(i));
        }

        var pages = new[] { await ListAsync("pageSize=2&page=1"), await ListAsync("pageSize=2&page=2"), await ListAsync("pageSize=2&page=3") };

        Assert.All(pages, p => Assert.Equal((5, 3), (p.TotalCount, p.TotalPages)));
        Assert.Equal([2, 2, 1], pages.Select(p => p.Items.Count));
        Assert.Equal(5, pages.SelectMany(p => p.Items).Select(t => t.Id).Distinct().Count());
        Assert.Empty((await ListAsync("page=99")).Items);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("month=1")]
    [InlineData("year=2025&month=13")]
    [InlineData("year=2025&from=2025-01-01")]
    [InlineData("from=2025-02-01&to=2025-01-01")]
    [InlineData("minAmount=5&maxAmount=1")]
    [InlineData("sortBy=password")]
    [InlineData("from=yesterday")]
    public async Task List_InvalidQuery_Returns400(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"/api/transactions?{query}")).StatusCode);

    [Fact]
    public async Task AnotherUser_CannotSeeOrUseMyData()
    {
        var mine = await CreateAsync(Expense(5m));
        var url = $"/api/transactions/{mine.Id}";
        var attacker = factory.CreateClient();
        await attacker.AuthenticateAsNewUserAsync();
        var theirAccount = await attacker.CreateAccountAsync("Theirs");
        var theirCategory = await attacker.CategoryIdAsync("Groceries");
        var valid = Expense(1m) with { AccountId = theirAccount, CategoryId = theirCategory };

        HttpResponseMessage[] attempts =
        [
            await attacker.GetAsync(url),
            await attacker.PutAsJsonAsync(url, valid, TestJson.Options),
            await attacker.DeleteAsync(url),
            await attacker.PostTransactionAsync(valid with { AccountId = _account }),
            await attacker.PostTransactionAsync(valid with { CategoryId = _groceries }),
            await attacker.GetAsync($"/api/accounts/{_account}/transactions"),
            await attacker.GetAsync($"/api/accounts/{_account}/balance")
        ];

        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Empty((await attacker.GetAsync<PagedResponse<TransactionResponse>>($"/api/transactions?accountId={_account}")).Items);
        Assert.Equal(mine, await _client.GetAsync<TransactionResponse>(url));
        Assert.Equal(995m, await _client.BalanceAsync(_account));
    }

    [Fact]
    public async Task Database_RejectsBadRows_EvenWithoutTheService()
    {
        var other = factory.CreateClient();
        await other.AuthenticateAsNewUserAsync();
        var othersAccount = await other.CreateAccountAsync("Other");
        Transaction Row(Guid account, decimal amount, Guid? category) => new()
        {
            UserId = _userId, AccountId = account, CategoryId = category, Amount = amount,
            Type = TransactionType.Expense, Currency = "AUD", TransactionDate = DefaultDate
        };

        foreach (var bad in new[] { Row(othersAccount, 1m, _groceries), Row(_account, -1m, _groceries), Row(_account, 1m, null) })
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Transactions.Add(bad);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Database_RejectsTheSecondOfTwoSimultaneousEdits()
    {
        var id = (await CreateAsync(Expense(5m))).Id;
        using var scope1 = factory.Services.CreateScope();
        using var scope2 = factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var db2 = scope2.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db1.Transactions.SingleAsync(t => t.Id == id)).Amount = 6m;
        (await db2.Transactions.SingleAsync(t => t.Id == id)).Amount = 7m;

        await db1.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
    }
}
