using System.Net.Http.Headers;
using System.Net.Http.Json;
using PersonalFinance.API.Infrastructure;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.IntegrationTests.Infrastructure;

public static class AuthTestExtensions
{
    public const string DefaultPassword = "correct-horse-battery";

    /// <summary>A new email every time, so tests sharing one database never collide.</summary>
    public static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    public static async Task<AuthResponse> RegisterAsync(this HttpClient client, string? email = null) =>
        (await client.RegisterWithRefreshTokenAsync(email)).Auth;

    /// <summary>Registers a new user and returns the body plus the refresh token from the cookie.</summary>
    public static async Task<(AuthResponse Auth, string RefreshToken)> RegisterWithRefreshTokenAsync(
        this HttpClient client, string? email = null)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email ?? UniqueEmail(), DefaultPassword, "Test User", "AUD"));

        response.EnsureSuccessStatusCode();
        return ((await response.Content.ReadFromJsonAsync<AuthResponse>())!, RefreshTokenFrom(response)!);
    }

    /// <summary>Registers a new user and sends their token with every later request.</summary>
    public static async Task<AuthResponse> AuthenticateAsNewUserAsync(this HttpClient client)
    {
        var auth = await client.RegisterAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }

    /// <summary>The whole Set-Cookie header for the refresh token, or null when the response sets none.</summary>
    public static string? RefreshCookieHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(RefreshTokenCookie.Name + "=", StringComparison.Ordinal))
            : null;

    /// <summary>The refresh token value the response put in the cookie, or null.</summary>
    public static string? RefreshTokenFrom(HttpResponseMessage response) =>
        RefreshCookieHeader(response)?.Split(';')[0][(RefreshTokenCookie.Name.Length + 1)..];

    /// <summary>
    /// POSTs to /api/auth/{action} the way a browser would, with the refresh token cookie
    /// (when given) and an Origin header (when given).
    /// </summary>
    public static Task<HttpResponseMessage> PostAuthAsync(
        this HttpClient client, string action, string? refreshToken, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/{action}");
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        }

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return client.SendAsync(request);
    }
}
