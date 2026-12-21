using System.Net.Http.Headers;
using System.Net.Http.Json;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.IntegrationTests.Infrastructure;

public static class AuthTestExtensions
{
    public const string DefaultPassword = "correct-horse-battery";

    /// <summary>A new email every time, so tests sharing one database never collide.</summary>
    public static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    public static async Task<AuthResponse> RegisterAsync(this HttpClient client, string? email = null)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email ?? UniqueEmail(), DefaultPassword, "Test User", "AUD"));

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    /// <summary>Registers a new user and sends their token with every later request.</summary>
    public static async Task<AuthResponse> AuthenticateAsNewUserAsync(this HttpClient client)
    {
        var auth = await client.RegisterAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }
}
