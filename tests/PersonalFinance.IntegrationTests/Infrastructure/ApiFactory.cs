using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinance.API.Data;
using Testcontainers.PostgreSql;

namespace PersonalFinance.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the REAL application in memory (WebApplicationFactory) against a REAL,
/// throwaway PostgreSQL started in Docker (Testcontainers).
///
/// Why not EF's InMemory provider? It ignores check constraints, foreign keys,
/// unique indexes and Postgres SQL. Tests would pass on bugs Postgres would reject.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same major version as current Supabase projects.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Overrides whatever is in appsettings / user-secrets: tests never touch Supabase.
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());

        // A throwaway key, and a high limit because every test shares one "IP address".
        builder.UseSetting("Jwt:SigningKey", "integration-tests-only-signing-key-0123456789");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "10000");
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Apply migrations exactly like production will, proving they run on real Postgres.
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

/// <summary>
/// Every test class marked [Collection(ApiCollection.Name)] shares ONE factory and ONE
/// container. Starting Postgres takes a few seconds, so we do it once per test run.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
