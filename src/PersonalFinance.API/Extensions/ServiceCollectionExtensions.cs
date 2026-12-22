using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Infrastructure;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Services.Implementations;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Extensions;

/// <summary>
/// Groups service registrations by concern so Program.cs stays short.
/// Authentication, authorization and rate limiting are in SecurityExtensions.
/// </summary>
public static class ServiceCollectionExtensions
{
    public const string CorsPolicyName = "DefaultCors";

    /// <summary>
    /// Registers EF Core with the Npgsql (PostgreSQL) provider and a database health check.
    /// </summary>
    public static IServiceCollection AddDatabase(this IServiceCollection services)
    {
        // Injected instead of calling DateTime.UtcNow so tests can control the clock.
        services.AddSingleton(TimeProvider.System);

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
                    "Development reads it from appsettings.Development.json; " +
                    "elsewhere, set the ConnectionStrings__DefaultConnection environment variable.");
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
    /// Registers controllers, validation, OpenAPI, ProblemDetails error handling and CORS.
    /// </summary>
    public static IServiceCollection AddApiDefaults(this IServiceCollection services, IConfiguration configuration)
    {
        var mvc = services.AddControllers(options =>
        {
            options.Filters.Add<FluentValidationFilter>();

            // Otherwise MVC adds its own "field is required" errors for non-nullable strings
            // before our validators run. One source of validation rules is enough.
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        });

        // Enums travel as text ("Savings"), and numbers are refused, so 99 is not a valid type.
        // MVC and the OpenAPI generator read two different JSON settings, hence both lines.
        var enumConverter = new JsonStringEnumConverter(allowIntegerValues: false);
        mvc.AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(enumConverter);

            // The default messages name our C# types. The error key still says which field was wrong.
            options.AllowInputFormatterExceptionMessages = false;
        });
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(enumConverter));

        services.AddValidatorsFromAssemblyContaining<Program>();

        // Built-in OpenAPI document generation (.NET 9+). Swagger UI only renders it.
        services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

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
                .AllowAnyMethod()
                // Lets the browser send the refresh token cookie with cross-origin requests.
                // Safe only because the origins are an explicit list, never "any".
                .AllowCredentials());
        });

        return services;
    }

    /// <summary>Registers the application's own services (business logic).</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<ITokenService, TokenService>();

        // Scoped = one instance per HTTP request, the same lifetime as the DbContext they use.
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ITransactionService, TransactionService>();
        services.AddScoped<ITransferService, TransferService>();
        services.AddScoped<IBudgetService, BudgetService>();
        services.AddScoped<IReportService, ReportService>();

        return services;
    }
}
