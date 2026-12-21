using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using PersonalFinance.API.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Our largest valid request is a few KB; the default limit is 30 MB. Must be set in code:
// Kestrel ignores "Limits" in appsettings.json.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 64 * 1024);

// ---------------------------------------------------------------------------
// 1. Register services (dependency injection container)
//    The details live in Extensions/ServiceCollectionExtensions.cs so this file
//    stays a readable "table of contents" for the application.
// ---------------------------------------------------------------------------
builder.Services
    .AddDatabase()
    .AddApiDefaults(builder.Configuration)
    .AddSecurity()
    .AddApplicationServices()
    .AddHosting();

var app = builder.Build();

// ---------------------------------------------------------------------------
// 2. Configure the HTTP request pipeline
//    ORDER MATTERS: each middleware wraps everything registered after it.
// ---------------------------------------------------------------------------

// First, so that everything after it sees the real client address and scheme.
app.UseForwardedHeaders();

// Outside the exception handler, so it logs the final status code.
app.UseHttpLogging();

// Catches any unhandled exception further down the pipeline and
// turns it into a safe ProblemDetails (RFC 7807) response via GlobalExceptionHandler.
app.UseExceptionHandler();

// Turns empty error responses (e.g. 404 for an unknown route) into ProblemDetails
// so clients always receive the same error shape.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Serves the OpenAPI document at /openapi/v1.json ...
    app.MapOpenApi().AllowAnonymous();

    // ... and the interactive Swagger UI at /swagger, which reads that document.
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Personal Finance API v1");
    });
}
else
{
    // Tells browsers to only ever use HTTPS for this host.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseCors(ServiceCollectionExtensions.CorsPolicyName);

app.UseRateLimiter();

// Authentication = who are you? (validates the JWT and fills HttpContext.User)
// Authorization  = may you do this? (needs the first answer, so it comes second)
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Ready for traffic? Checks the database: "Healthy" (200) or "Unhealthy" (503).
app.MapHealthChecks("/health").AllowAnonymous().WithHttpLogging(HttpLoggingFields.None);

// Is the process alive? Runs no checks: restarting this app would not repair a database outage.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
    .AllowAnonymous()
    .WithHttpLogging(HttpLoggingFields.None);

app.Run();

/// <summary>
/// Exposes the compiler-generated Program class so the integration test project
/// can boot the real application with WebApplicationFactory&lt;Program&gt;.
/// </summary>
public partial class Program;
