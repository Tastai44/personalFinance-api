using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinance.API.Data;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.IntegrationTests.Infrastructure;
using static PersonalFinance.IntegrationTests.Infrastructure.AuthTestExtensions;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    private Task<HttpResponseMessage> RefreshAsync(string token) =>
        _client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(token));

    [Fact]
    public async Task Register_Returns201_AndStoresOnlyHashes()
    {
        var email = UniqueEmail();
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(email, DefaultPassword, "Test User", "AUD"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal(email, auth.User.Email);
        Assert.NotEqual(default, auth.User.CreatedAt);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.Include(u => u.RefreshTokens).SingleAsync(u => u.Id == auth.User.Id);
        Assert.DoesNotContain(DefaultPassword, user.PasswordHash);
        Assert.NotEqual(auth.RefreshToken, Assert.Single(user.RefreshTokens).TokenHash);
    }

    [Fact]
    public async Task Register_DuplicateEmailInDifferentCase_Returns409()
    {
        var auth = await _client.RegisterAsync();

        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(auth.User.Email.ToUpperInvariant(), DefaultPassword, "Other", "AUD"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_SameEmailConcurrently_CreatesExactlyOneAccount()
    {
        var request = new RegisterRequest(UniqueEmail(), DefaultPassword, "Test User", "AUD");

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => _client.PostAsJsonAsync("/api/auth/register", request)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Register_InvalidRequest_ReturnsErrorForEveryField()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest("not-an-email", "short", "", "aud"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal(["baseCurrency", "displayName", "email", "password"], problem.Errors.Keys.Order());
    }

    [Fact]
    public async Task Register_MissingFields_Returns400_Not500()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsWorkingToken()
    {
        var registered = await _client.RegisterAsync();

        var response = await LoginAsync(registered.User.Email, DefaultPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var me = await _client.GetFromJsonAsync<UserResponse>("/api/users/me");
        Assert.Equal(registered.User.Id, me!.Id);
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_AreIndistinguishable()
    {
        var auth = await _client.RegisterAsync();

        var wrongPassword = await LoginAsync(auth.User.Email, "wrong-password");
        var unknownEmail = await LoginAsync(UniqueEmail(), DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(
            (await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail,
            (await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReplayRevokesEverySession()
    {
        var auth = await _client.RegisterAsync();

        var first = await RefreshAsync(auth.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var rotated = (await first.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.NotEqual(auth.RefreshToken, rotated.RefreshToken);

        // Replaying the used token fails, and also kills the token that replaced it.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(auth.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(rotated.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_SameTokenConcurrently_SucceedsAtMostOnce()
    {
        var auth = await _client.RegisterAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(auth.RefreshToken)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Refresh_ExpiredToken_Returns401()
    {
        var auth = await _client.RegisterAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.RefreshTokens.Where(t => t.UserId == auth.User.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(auth.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken()
    {
        var auth = await _client.RegisterAsync();

        var logout = await _client.PostAsJsonAsync("/api/auth/logout", new RefreshTokenRequest(auth.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(auth.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Login_OverRateLimit_Returns429()
    {
        // Same app, stricter limit.
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitsPerMinute", "2"));
        var client = limited.CreateClient();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 3; i++)
        {
            statuses.Add((await client.PostAsJsonAsync(
                "/api/auth/login", new LoginRequest(UniqueEmail(), DefaultPassword))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }
}
