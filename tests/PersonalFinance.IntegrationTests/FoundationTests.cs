using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinance.API.Data;
using PersonalFinance.IntegrationTests.Infrastructure;

namespace PersonalFinance.IntegrationTests;

/// <summary>
/// Phase 1 acceptance tests: the app boots, reaches the database,
/// stores its tables in the "finance" schema, and returns consistent errors.
/// </summary>
[Collection(ApiCollection.Name)]
public class FoundationTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsHealthy_WhenDatabaseIsReachable()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnknownRoute_ReturnsProblemDetails404()
    {
        // Deny by default: anonymous callers get 401 even for unknown routes, so log in first.
        await _client.AuthenticateAsNewUserAsync();

        var response = await _client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, body.RootElement.GetProperty("status").GetInt32());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _), "Error responses should carry a traceId.");
    }

    [Fact]
    public async Task Migrations_AreStoredInFinanceSchema_NotPublic()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var schemas = await db.Database
            .SqlQuery<string>($"""
                SELECT table_schema AS "Value"
                FROM information_schema.tables
                WHERE table_name = '__ef_migrations_history'
                """)
            .ToListAsync();

        Assert.Equal([ApplicationDbContext.Schema], schemas);
    }
}
