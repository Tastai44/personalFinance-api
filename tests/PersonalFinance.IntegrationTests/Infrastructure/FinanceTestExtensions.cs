using System.Net;
using System.Net.Http.Json;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.IntegrationTests.Infrastructure;

/// <summary>Shortcuts for setting up data through the real API.</summary>
public static class FinanceTestExtensions
{
    public static readonly DateOnly DefaultDate = new(2025, 6, 15);

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.True(
            response.StatusCode == expected,
            $"Expected {expected}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(TestJson.Options))!;
    }

    public static async Task<T> GetAsync<T>(this HttpClient client, string url) =>
        await (await client.GetAsync(url)).ReadAsync<T>();

    public static async Task<Guid> CreateAccountAsync(
        this HttpClient client, string name, decimal openingBalance = 0, string currency = "AUD")
    {
        var response = await client.PostAsJsonAsync(
            "/api/accounts",
            new SaveAccountRequest(name, AccountType.Everyday, currency, openingBalance, null),
            TestJson.Options);
        return (await response.ReadAsync<AccountResponse>(HttpStatusCode.Created)).Id;
    }

    public static async Task<Guid> CategoryIdAsync(this HttpClient client, string name) =>
        (await client.GetAsync<List<CategoryResponse>>("/api/categories")).Single(c => c.Name == name).Id;

    public static async Task<decimal> BalanceAsync(this HttpClient client, Guid accountId, string query = "") =>
        (await client.GetAsync<AccountBalanceResponse>($"/api/accounts/{accountId}/balance{query}")).Balance;

    public static Task<HttpResponseMessage> PostTransactionAsync(this HttpClient client, SaveTransactionRequest request) =>
        client.PostAsJsonAsync("/api/transactions", request, TestJson.Options);

    public static Task<HttpResponseMessage> PostTransferAsync(
        this HttpClient client, Guid from, Guid to, decimal amount, DateOnly? date = null) =>
        client.PostAsJsonAsync("/api/transfers", new SaveTransferRequest(from, to, amount, date ?? DefaultDate, null, null));
}
