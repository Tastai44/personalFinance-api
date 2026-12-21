using System.Net;
using System.Net.Http.Json;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.IntegrationTests.Infrastructure;
using static PersonalFinance.IntegrationTests.Infrastructure.FinanceTestExtensions;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class TransfersTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private Guid _everyday, _savings;

    public async Task InitializeAsync()
    {
        await _client.AuthenticateAsNewUserAsync();
        _everyday = await _client.CreateAccountAsync("Everyday", 1000m);
        _savings = await _client.CreateAccountAsync("Savings", 100m);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<TransferResponse> CreateAsync(decimal amount) =>
        await (await _client.PostTransferAsync(_everyday, _savings, amount)).ReadAsync<TransferResponse>(HttpStatusCode.Created);

    private async Task<(decimal Everyday, decimal Savings)> BalancesAsync() =>
        (await _client.BalanceAsync(_everyday), await _client.BalanceAsync(_savings));

    private Task<PagedResponse<TransactionResponse>> ListAsync(string query = "") =>
        _client.GetAsync<PagedResponse<TransactionResponse>>($"/api/transactions{query}");

    [Fact]
    public async Task Create_MovesMoney_AsTwoLinkedLegs_ThatAreNotIncomeOrExpense()
    {
        var transfer = await CreateAsync(250m);

        Assert.Equal((750m, 350m), await BalancesAsync());
        var fetched = await _client.GetAsync<TransferResponse>($"/api/transfers/{transfer.Id}");
        Assert.Equal(
            (transfer.Id, _everyday, _savings, 250m),
            (fetched.Id, fetched.FromAccountId, fetched.ToAccountId, fetched.Amount));
        var legs = (await ListAsync()).Items;
        Assert.Equal([TransactionType.TransferOut, TransactionType.TransferIn], legs.Select(t => t.Type).Order());
        Assert.All(legs, t => Assert.Equal((transfer.Id, 250m, null), (t.TransferId, t.Amount, t.CategoryId)));
        Assert.Empty((await ListAsync("?type=Income")).Items);
        Assert.Empty((await ListAsync("?type=Expense")).Items);
    }

    [Fact]
    public async Task Update_ChangesBothLegs_AndDeleteRemovesBoth()
    {
        var url = $"/api/transfers/{(await CreateAsync(250m)).Id}";

        // Reversed direction and a new amount.
        var response = await _client.PutAsJsonAsync(
            url, new SaveTransferRequest(_savings, _everyday, 40m, new DateOnly(2025, 7, 1), "Correction", null));
        await response.ReadAsync<TransferResponse>();

        Assert.Equal((1040m, 60m), await BalancesAsync());
        Assert.All((await ListAsync()).Items, t =>
            Assert.Equal((new DateOnly(2025, 7, 1), "Correction"), (t.TransactionDate, t.Description)));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal((1000m, 100m), await BalancesAsync());
        Assert.Empty((await ListAsync()).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task SingleLeg_CannotBeChangedThroughTransactions()
    {
        await CreateAsync(250m);
        var leg = (await ListAsync()).Items[0];
        var edit = new SaveTransactionRequest(
            _everyday, await _client.CategoryIdAsync("Rent"), TransactionType.Expense, 1m, DefaultDate, null, null);

        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/transactions/{leg.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await _client.PutAsJsonAsync($"/api/transactions/{leg.Id}", edit, TestJson.Options)).StatusCode);
        Assert.Equal((750m, 350m), await BalancesAsync());
    }

    [Fact]
    public async Task Create_InvalidTransfers_AreRejected_AndStoreNothing()
    {
        var baht = await _client.CreateAccountAsync("Thai", currency: "THB");
        var archived = await _client.CreateAccountAsync("Old");
        await _client.PostAsync($"/api/accounts/{archived}/archive", null);

        async Task Check(HttpStatusCode expected, Guid from, Guid to, decimal amount = 1m) =>
            Assert.Equal(expected, (await _client.PostTransferAsync(from, to, amount)).StatusCode);

        await Check(HttpStatusCode.BadRequest, _everyday, _everyday);
        await Check(HttpStatusCode.BadRequest, _everyday, _savings, amount: 0m);
        await Check(HttpStatusCode.BadRequest, _everyday, baht);
        await Check(HttpStatusCode.BadRequest, _everyday, archived);
        await Check(HttpStatusCode.NotFound, _everyday, Guid.NewGuid());
        Assert.Empty((await ListAsync()).Items);
    }

    [Fact]
    public async Task AnotherUser_CannotSeeChangeOrDrainMyAccounts()
    {
        var transfer = await CreateAsync(250m);
        var url = $"/api/transfers/{transfer.Id}";
        var attacker = factory.CreateClient();
        await attacker.AuthenticateAsNewUserAsync();
        var a = await attacker.CreateAccountAsync("A");
        var b = await attacker.CreateAccountAsync("B");

        HttpResponseMessage[] attempts =
        [
            await attacker.GetAsync(url),
            await attacker.PutAsJsonAsync(url, new SaveTransferRequest(a, b, 1m, DefaultDate, null, null)),
            await attacker.DeleteAsync(url),
            await attacker.PostTransferAsync(_everyday, a, 500m),
            await attacker.PostTransferAsync(a, _everyday, 500m)
        ];

        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal((750m, 350m), await BalancesAsync());
    }

    [Fact]
    public async Task OppositeTransfersAtTheSameTime_DoNotDeadlock_OrLoseMoney()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => i % 2 == 0
            ? _client.PostTransferAsync(_everyday, _savings, 10m)
            : _client.PostTransferAsync(_savings, _everyday, 3m)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal((930m, 170m), await BalancesAsync());
    }
}
