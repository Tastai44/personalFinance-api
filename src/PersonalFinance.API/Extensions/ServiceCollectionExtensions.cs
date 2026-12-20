using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Infrastructure;

namespace PersonalFinance.API.Extensions;

/// <summary>
/// Groups service registrations by concern so Program.cs stays short.
/// Each phase adds a new method here (AddAuthentication, AddApplicationServices, ...).
/// </summary>
public static class ServiceCollectionExtensions
{
    public const string CorsPolicyName = "DefaultCors";

    /// <summary>
    /// Registers EF Core with the Npgsql (PostgreSQL) provider and a database health check.
    /// </summary>
    public static IServiceCollection AddDatabase(this IServiceCollection services)
    {
        // The (serviceProvider, options) overload reads the connection string lazily,
        // when a DbContext is first created, rather than at startup. That lets the
        // integration tests swap in a throwaway Postgres container's connection string.
        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' is not configured. " +
                    "Set it with: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<value>\"");
            }

            options
                .UseNpgsql(connectionString, npgsql =>
                    // Keep EF's migration bookkeeping table inside our own schema too.
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", ApplicationDbContext.Schema))
                // PascalCase C# names -> snake_case Postgres names (TransactionDate -> transaction_date).
                // Unquoted snake_case is the Postgres convention and much nicer in the Supabase SQL editor.
                .UseSnakeCaseNamingConvention();
        });

        // Runs DbContext.Database.CanConnectAsync() when /health is requested.
        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>("database");

        return services;
    }

    /// <summary>
    /// Registers controllers, OpenAPI, ProblemDetails error handling and CORS.
    /// </summary>
    public static IServiceCollection AddApiDefaults(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();

        // Built-in OpenAPI document generation (.NET 9+). Swagger UI only renders it.
        services.AddOpenApi();

        // Standard RFC 7807 error bodies; also adds a traceId to every error response.
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // Only origins listed in configuration may call the API from a browser.
        // An empty list means "no browser origins allowed": safe default until a frontend exists.
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy(CorsPolicyName, policy => policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod());
        });

        return services;
    }
}
