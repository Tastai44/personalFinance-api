using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PersonalFinance.API.Data;
using PersonalFinance.API.Data.Seed;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.IntegrationTests.Infrastructure;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class CategoriesTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public Task InitializeAsync() => _client.AuthenticateAsNewUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> PostAsync(string name, CategoryType? type = CategoryType.Expense, string? color = null) =>
        _client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest(name, type, color, null), TestJson.Options);

    private async Task<CategoryResponse> CreateAsync(string name)
    {
        var response = await PostAsync(name);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CategoryResponse>(TestJson.Options))!;
    }

    private static async Task<List<CategoryResponse>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<List<CategoryResponse>>($"/api/categories{query}", TestJson.Options))!;

    [Fact]
    public async Task NewUser_GetsOwnCopiesOfTheDefaults()
    {
        var other = factory.CreateClient();
        await other.AuthenticateAsNewUserAsync();

        var mine = await ListAsync(_client);
        var theirs = await ListAsync(other);

        Assert.Equal(20, mine.Count);
        Assert.All(mine, c => Assert.True(c.IsDefault));
        Assert.Equal(mine.Select(c => c.Name), theirs.Select(c => c.Name));
        Assert.Empty(mine.Select(c => c.Id).Intersect(theirs.Select(c => c.Id)));
    }

    [Fact]
    public async Task List_FiltersByType()
    {
        var income = await ListAsync(_client, "?type=Income");

        Assert.Equal(7, income.Count);
        Assert.All(income, c => Assert.Equal(CategoryType.Income, c.Type));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/categories?type=Nonsense")).StatusCode);
    }

    [Fact]
    public async Task Create_CustomCategory_IsReachableAtItsLocation()
    {
        var response = await PostAsync("  Pets ", color: "#A1b2C3");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var fetched = (await _client.GetFromJsonAsync<CategoryResponse>(response.Headers.Location, TestJson.Options))!;
        Assert.Equal(("Pets", CategoryType.Expense, "#A1b2C3", false), (fetched.Name, fetched.Type, fetched.Color, fetched.IsDefault));
    }

    [Fact]
    public async Task Create_InvalidRequest_ReturnsErrorForEveryField()
    {
        var response = await PostAsync("", type: null, color: "red");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal(["color", "name", "type"], problem.Errors.Keys.Order());
    }

    [Fact]
    public async Task Names_AreUniquePerType()
    {
        // "Gifts" exists as a default income category.
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync("Gifts", CategoryType.Income)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync("Gifts", CategoryType.Expense)).StatusCode);
    }

    [Fact]
    public async Task Update_DefaultCategory_ChangesOnlyMyCopy_AndNeverTheType()
    {
        var other = factory.CreateClient();
        await other.AuthenticateAsNewUserAsync();
        var rent = (await ListAsync(_client)).Single(c => c.Name == "Rent");

        // The extra "type" property is not part of the request and must be ignored.
        var response = await _client.PutAsJsonAsync(
            $"/api/categories/{rent.Id}", new { name = "Mortgage", type = "Income", color = "#000000" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<CategoryResponse>(TestJson.Options))!;
        Assert.Equal(("Mortgage", CategoryType.Expense), (updated.Name, updated.Type));
        Assert.Contains(await ListAsync(other), c => c.Name == "Rent");
    }

    [Fact]
    public async Task Archive_HidesCategory_AndUnarchiveFailsIfNameWasReused()
    {
        var original = await CreateAsync("Pets");
        var url = $"/api/categories/{original.Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync($"{url}/archive", null)).StatusCode);
        Assert.DoesNotContain(await ListAsync(_client), c => c.Id == original.Id);
        Assert.Contains(await ListAsync(_client, "?includeArchived=true"), c => c.Id == original.Id);

        var replacement = await CreateAsync("Pets");
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsync($"{url}/unarchive", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/categories/{replacement.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync($"{url}/unarchive", null)).StatusCode);
        Assert.Contains(await ListAsync(_client), c => c.Id == original.Id);
    }

    [Fact]
    public async Task AnotherUsersCategory_IsInvisibleAndUntouchable()
    {
        var category = await CreateAsync("Private");
        var url = $"/api/categories/{category.Id}";
        var attacker = factory.CreateClient();
        await attacker.AuthenticateAsNewUserAsync();

        HttpResponseMessage[] attempts =
        [
            await attacker.GetAsync(url),
            await attacker.PutAsJsonAsync(url, new UpdateCategoryRequest("Hacked", null, null)),
            await attacker.PostAsync($"{url}/archive", null),
            await attacker.PostAsync($"{url}/unarchive", null),
            await attacker.DeleteAsync(url)
        ];

        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.DoesNotContain(await ListAsync(attacker, "?includeArchived=true"), c => c.Id == category.Id);
        Assert.Equal(category, await _client.GetFromJsonAsync<CategoryResponse>(url, TestJson.Options));
    }

    [Fact]
    public async Task Migration_GivesExistingUsersTheSameDefaults()
    {
        // A second, empty database in the same container, stopped just before AddCategories.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.SetConnectionString(new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString())
        {
            Database = $"backfill_{Guid.NewGuid():N}"
        }.ConnectionString);
        await db.Database.MigrateAsync("AddAccounts");
        var userId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO finance.users
                (id, email, normalized_email, password_hash, display_name, base_currency, role, created_at, updated_at)
            VALUES ({userId}, 'old@example.com', 'OLD@EXAMPLE.COM', 'x', 'Old', 'AUD', 'User', now(), now())
            """);

        await db.Database.MigrateAsync();

        var actual = await db.Categories.Where(c => c.UserId == userId && c.IsDefault && !c.IsArchived).ToListAsync();
        Assert.Equal(
            DefaultCategories.CreateFor(userId).Select(c => (c.Type, c.Name, c.Color, c.Icon)).Order(),
            actual.Select(c => (c.Type, c.Name, c.Color, c.Icon)).Order());
    }
}
