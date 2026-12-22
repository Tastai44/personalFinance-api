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

    private Task<HttpResponseMessage> RefreshAsync(string? token, string? origin = null) =>
        _client.PostAuthAsync("refresh", token, origin);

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
        var refreshToken = RefreshTokenFrom(response);
        Assert.False(string.IsNullOrEmpty(refreshToken));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.Include(u => u.RefreshTokens).SingleAsync(u => u.Id == auth.User.Id);
        Assert.DoesNotContain(DefaultPassword, user.PasswordHash);
        Assert.NotEqual(refreshToken, Assert.Single(user.RefreshTokens).TokenHash);
    }

    [Theory]
    [InlineData("register")]
    [InlineData("login")]
    public async Task RefreshToken_IsOnlyInAProtectedCookie_NeverInTheBody(string action)
    {
        var email = UniqueEmail();
        var response = action == "register"
            ? await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, DefaultPassword, "Test User", "AUD"))
            : await LoginAsync((await _client.RegisterAsync()).User.Email, DefaultPassword);

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(RefreshTokenFrom(response)!, body);

        var cookie = RefreshCookieHeader(response)!.ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
        Assert.Contains("expires=", cookie);
    }

    [Fact]
    public async Task BrowserLikeClient_StaysLoggedIn_ThroughTheCookieAlone()
    {
        // Stores cookies and sends them back like a browser. Secure cookies need https.
        var browser = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        await browser.RegisterAsync();

        var refreshed = await browser.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var auth = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;

        var logout = await browser.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("expires=thu, 01 jan 1970", RefreshCookieHeader(logout)!.ToLowerInvariant());

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.NotEmpty(auth.AccessToken);
    }

    [Fact]
    public async Task Refresh_WithoutCookie_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(null)).StatusCode);
    }

    [Fact]
    public async Task Refresh_OverlongCookie_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(new string('a', 300))).StatusCode);
    }

    [Theory]
    [InlineData("refresh")]
    [InlineData("logout")]
    [InlineData("login")]
    public async Task CookieEndpoints_FromAnUntrustedWebsite_Return403(string action)
    {
        var (_, refreshToken) = await _client.RegisterWithRefreshTokenAsync();

        var response = await _client.PostAuthAsync(action, refreshToken, origin: "https://evil.example");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        // The token was not used up: the real site can still refresh with it.
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_FromAConfiguredOrigin_Works()
    {
        using var app = factory.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "https://app.example.com"));
        var client = app.CreateClient();
        var (_, refreshToken) = await client.RegisterWithRefreshTokenAsync();

        var response = await client.PostAuthAsync("refresh", refreshToken, origin: "https://app.example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Cors_AllowsCredentials_ForAConfiguredOriginOnly()
    {
        using var app = factory.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "https://app.example.com"));
        var client = app.CreateClient();

        async Task<HttpResponseMessage> PreflightFrom(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/refresh");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            return await client.SendAsync(request);
        }

        var trusted = await PreflightFrom("https://app.example.com");
        Assert.Equal("https://app.example.com", trusted.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", trusted.Headers.GetValues("Access-Control-Allow-Credentials").Single());

        var untrusted = await PreflightFrom("https://evil.example");
        Assert.False(untrusted.Headers.Contains("Access-Control-Allow-Origin"));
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
        var (_, original) = await _client.RegisterWithRefreshTokenAsync();

        var first = await RefreshAsync(original);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var rotated = RefreshTokenFrom(first);
        Assert.False(string.IsNullOrEmpty(rotated));
        Assert.NotEqual(original, rotated);

        // Replaying the used token fails, and also kills the token that replaced it.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(original)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(rotated)).StatusCode);
    }

    [Fact]
    public async Task Refresh_SameTokenConcurrently_SucceedsAtMostOnce()
    {
        var (_, refreshToken) = await _client.RegisterWithRefreshTokenAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(refreshToken)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Refresh_ExpiredToken_Returns401()
    {
        var (auth, refreshToken) = await _client.RegisterWithRefreshTokenAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.RefreshTokens.Where(t => t.UserId == auth.User.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken_AndDeletesTheCookie()
    {
        var (_, refreshToken) = await _client.RegisterWithRefreshTokenAsync();

        var logout = await _client.PostAuthAsync("logout", refreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal("", RefreshTokenFrom(logout));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_AfterLogout_DoesNotEndOtherSessions()
    {
        var (auth, loggedOut) = await _client.RegisterWithRefreshTokenAsync();
        var otherSession = RefreshTokenFrom(await LoginAsync(auth.User.Email, DefaultPassword));
        await _client.PostAuthAsync("logout", loggedOut);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(loggedOut)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(otherSession)).StatusCode);
    }

    [Fact]
    public async Task Logout_WithoutCookie_Returns204()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAuthAsync("logout", null)).StatusCode);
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
