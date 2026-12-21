using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.IntegrationTests.Infrastructure;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AccountsTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    // Every test starts as a brand-new user with no accounts.
    public Task InitializeAsync() => _client.AuthenticateAsNewUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static SaveAccountRequest Request(string name = "Everyday", decimal openingBalance = 100m) =>
        new(name, AccountType.Everyday, "AUD", openingBalance, null);

    private Task<HttpResponseMessage> PostAsync(SaveAccountRequest request) =>
        _client.PostAsJsonAsync("/api/accounts", request, TestJson.Options);

    private async Task<AccountResponse> CreateAsync(SaveAccountRequest? request = null)
    {
        var response = await PostAsync(request ?? Request());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountResponse>(TestJson.Options))!;
    }

    private async Task<List<string>> ListNamesAsync(string query = "") =>
        (await _client.GetFromJsonAsync<List<AccountResponse>>($"/api/accounts{query}", TestJson.Options))!
            .ConvertAll(a => a.Name);

    [Fact]
    public async Task Create_ReturnsAccount_AndLocationHeaderWorks()
    {
        var response = await PostAsync(new("  Visa  ", AccountType.CreditCard, "AUD", -250.75m, "  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var fetched = (await _client.GetFromJsonAsync<AccountResponse>(response.Headers.Location, TestJson.Options))!;
        Assert.Equal("Visa", fetched.Name);
        Assert.Equal(AccountType.CreditCard, fetched.Type);
        Assert.Equal(-250.75m, fetched.OpeningBalance);
        Assert.Equal(-250.75m, fetched.CurrentBalance);
        Assert.Null(fetched.Description);
        Assert.False(fetched.IsArchived);
    }

    [Fact]
    public async Task Create_InvalidRequest_ReturnsErrorForEveryField()
    {
        var response = await PostAsync(new("", null, "dollars", 1.23456m, new string('x', 501)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal(["currency", "description", "name", "openingBalance", "type"], problem.Errors.Keys.Order());
    }

    [Theory]
    [InlineData("\"Spaceship\"")]
    [InlineData("99")]
    public async Task Create_UnknownType_Returns400(string typeJson)
    {
        var json = $$"""{ "name": "A", "type": {{typeJson}}, "currency": "AUD", "openingBalance": 0 }""";

        var response = await _client.PostAsync(
            "/api/accounts", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Names_AreUniquePerUser_ButNotAcrossUsers()
    {
        await CreateAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(Request())).StatusCode);

        await _client.AuthenticateAsNewUserAsync();
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(Request())).StatusCode);
    }

    [Fact]
    public async Task Update_ReplacesFields_AndRenamingToTakenNameReturns409()
    {
        await CreateAsync(Request("Taken"));
        var account = await CreateAsync(Request("Old"));
        var url = $"/api/accounts/{account.Id}";

        var updated = await _client.PutAsJsonAsync(
            url, new SaveAccountRequest("New", AccountType.Savings, "THB", 5m, "Holiday"), TestJson.Options);
        var conflict = await _client.PutAsJsonAsync(url, Request("Taken"), TestJson.Options);

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var fetched = (await _client.GetFromJsonAsync<AccountResponse>(url, TestJson.Options))!;
        Assert.Equal(
            ("New", AccountType.Savings, "THB", 5m, "Holiday"),
            (fetched.Name, fetched.Type, fetched.Currency, fetched.CurrentBalance, fetched.Description));
    }

    [Fact]
    public async Task Archive_HidesAccount_AndUnarchiveBringsItBack()
    {
        var account = await CreateAsync(Request("Old bank"));
        await CreateAsync(Request("Current bank"));

        var archive = await _client.PostAsync($"/api/accounts/{account.Id}/archive", null);

        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        Assert.Equal(["Current bank"], await ListNamesAsync());
        Assert.Equal(["Current bank", "Old bank"], await ListNamesAsync("?includeArchived=true"));

        await _client.PostAsync($"/api/accounts/{account.Id}/unarchive", null);
        Assert.Equal(["Current bank", "Old bank"], await ListNamesAsync());
    }

    [Fact]
    public async Task Unarchive_WhenNameWasReused_Returns409()
    {
        var original = await CreateAsync();
        await _client.PostAsync($"/api/accounts/{original.Id}/archive", null);
        await CreateAsync(); // the archived account's name is free again

        var response = await _client.PostAsync($"/api/accounts/{original.Id}/unarchive", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesAccount()
    {
        var url = $"/api/accounts/{(await CreateAsync()).Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task AnotherUsersAccount_IsInvisibleAndUntouchable()
    {
        var account = await CreateAsync(Request("Private"));
        var url = $"/api/accounts/{account.Id}";
        var attacker = factory.CreateClient();
        await attacker.AuthenticateAsNewUserAsync();

        HttpResponseMessage[] attempts =
        [
            await attacker.GetAsync(url),
            await attacker.PutAsJsonAsync(url, Request("Hacked"), TestJson.Options),
            await attacker.PostAsync($"{url}/archive", null),
            await attacker.PostAsync($"{url}/unarchive", null),
            await attacker.DeleteAsync(url)
        ];

        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Empty((await attacker.GetFromJsonAsync<List<AccountResponse>>(
            "/api/accounts?includeArchived=true", TestJson.Options))!);

        // Not just hidden from the attacker: the owner's data is really unchanged.
        var afterwards = await _client.GetFromJsonAsync<AccountResponse>(url, TestJson.Options);
        Assert.Equal(("Private", false), (afterwards!.Name, afterwards.IsArchived));
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/accounts")).StatusCode);
    }
}
