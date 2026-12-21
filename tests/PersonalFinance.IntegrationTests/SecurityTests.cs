using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinance.API.Data;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Services.Interfaces;
using PersonalFinance.IntegrationTests.Infrastructure;

namespace PersonalFinance.IntegrationTests;

/// <summary>Checks that apply to the whole API rather than to one feature.</summary>
[Collection(ApiCollection.Name)]
public class SecurityTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task EveryEndpoint_ExceptTheListedOnes_RejectsAnonymousCallers()
    {
        string[] publicRoutes = ["api/auth/register", "api/auth/login", "api/auth/refresh", "api/auth/logout", "/health"];
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => !publicRoutes.Contains(e.RoutePattern.RawText))
            .ToList();
        Assert.True(endpoints.Count >= 35, $"Only {endpoints.Count} endpoints found; is the test still looking in the right place?");

        foreach (var endpoint in endpoints)
        {
            var url = endpoint.RoutePattern.RawText!.Replace("{id:guid}", Guid.NewGuid().ToString());
            foreach (var method in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            {
                var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
                Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {url} returned {response.StatusCode}");
            }
        }
    }

    [Fact]
    public async Task UnexpectedError_Returns500_WithoutDetails()
    {
        using var broken = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<IAuthService>(_ => throw new InvalidOperationException("secret-connection-details"))));

        var response = await broken.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("a@b.com", "password"));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("traceId", body);
        Assert.DoesNotContain("secret", body);
        Assert.DoesNotContain("Exception", body);
    }

    [Fact]
    public async Task MalformedJson_Returns400_WithoutInternalTypeNames()
    {
        await _client.AuthenticateAsNewUserAsync();

        foreach (var json in new[] { """{ "type": "Spaceship" }""", """{ "openingBalance": "lots" }""", "{ not json", "" })
        {
            var response = await _client.PostAsync("/api/accounts", Json(json));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.DoesNotContain("PersonalFinance", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task NulCharacter_Returns400_Not500()
    {
        // Valid in JSON and in a C# string, but Postgres cannot store it in text.
        var login = await _client.PostAsync("/api/auth/login", Json("""{ "email": "a\u0000@b.com", "password": "password" }"""));
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);

        await _client.AuthenticateAsNewUserAsync();
        var create = await _client.PostAsync("/api/categories", Json("""{ "name": "a\u0000b", "type": "Expense" }"""));
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/transactions?search=a%00b")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_IsRateLimited()
    {
        // Registering uses one permit of the same limit.
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitsPerMinute", "3"));
        var client = limited.CreateClient();
        await client.AuthenticateAsNewUserAsync();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 3; i++)
        {
            statuses.Add((await client.PutAsJsonAsync(
                "/api/users/me/password", new ChangePasswordRequest($"guess-number-{i}", "new-password"))).StatusCode);
        }

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task Login_RemovesTheUsersExpiredRefreshTokens()
    {
        var auth = await _client.RegisterAsync();
        using var scope = factory.Services.CreateScope();
        var tokens = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .RefreshTokens.Where(t => t.UserId == auth.User.Id);
        await tokens.ExecuteUpdateAsync(set => set.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddDays(-1)));

        await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, AuthTestExtensions.DefaultPassword));

        Assert.True((await tokens.AsNoTracking().SingleAsync()).ExpiresAt > DateTime.UtcNow);
    }
}
