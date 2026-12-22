using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.IntegrationTests.Infrastructure;
using static PersonalFinance.IntegrationTests.Infrastructure.AuthTestExtensions;

namespace PersonalFinance.IntegrationTests;

[Collection(ApiCollection.Name)]
public class UsersTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Me_WithoutToken_Returns401ProblemDetails()
    {
        var response = await _client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Me_WithTamperedToken_Returns401()
    {
        var auth = await _client.RegisterAsync();
        var parts = auth.AccessToken.Split('.');
        var otherSignature = (await _client.RegisterAsync()).AccessToken.Split('.')[2];
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", $"{parts[0]}.{parts[1]}.{otherSignature}");

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task UpdateProfile_ChangesOnlyTheCallersProfile()
    {
        var otherClient = factory.CreateClient();
        await otherClient.AuthenticateAsNewUserAsync();
        await _client.AuthenticateAsNewUserAsync();

        var response = await _client.PutAsJsonAsync("/api/users/me", new UpdateProfileRequest("New Name", "THB"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await _client.GetFromJsonAsync<UserResponse>("/api/users/me");
        Assert.Equal(("New Name", "THB"), (me!.DisplayName, me.BaseCurrency));
        var other = await otherClient.GetFromJsonAsync<UserResponse>("/api/users/me");
        Assert.Equal(("Test User", "AUD"), (other!.DisplayName, other.BaseCurrency));
    }

    [Fact]
    public async Task ChangePassword_SwitchesPassword_AndEndsSessions()
    {
        var (auth, refreshToken) = await _client.RegisterWithRefreshTokenAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        const string newPassword = "a-brand-new-password";

        var response = await _client.PutAsJsonAsync(
            "/api/users/me/password", new ChangePasswordRequest(DefaultPassword, newPassword));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAuthAsync("refresh", refreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await PostStatusAsync("login", new LoginRequest(auth.User.Email, DefaultPassword)));
        Assert.Equal(HttpStatusCode.OK, await PostStatusAsync("login", new LoginRequest(auth.User.Email, newPassword)));
    }

    [Fact]
    public async Task ChangePassword_OldSessionOfAnotherDevice_DoesNotEndTheNewSession()
    {
        var (auth, otherDevice) = await _client.RegisterWithRefreshTokenAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        const string newPassword = "a-brand-new-password";
        await _client.PutAsJsonAsync("/api/users/me/password", new ChangePasswordRequest(DefaultPassword, newPassword));
        var login = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, newPassword));

        // The other device does not know about the change and refreshes as usual.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAuthAsync("refresh", otherDevice)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAuthAsync("refresh", RefreshTokenFrom(login))).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_Returns400()
    {
        await _client.AuthenticateAsNewUserAsync();

        var response = await _client.PutAsJsonAsync(
            "/api/users/me/password", new ChangePasswordRequest("wrong-password", "a-brand-new-password"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpStatusCode> PostStatusAsync<T>(string action, T body) =>
        (await _client.PostAsJsonAsync($"/api/auth/{action}", body)).StatusCode;
}
