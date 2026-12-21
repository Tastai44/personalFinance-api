using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Services.Interfaces;

public interface ITokenService
{
    /// <summary>Creates a short-lived signed JWT identifying the user.</summary>
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user);

    /// <summary>
    /// Creates a refresh token. The raw value goes to the client once;
    /// only the entity, which holds its hash, is saved.
    /// </summary>
    (string RawToken, RefreshToken Entity) CreateRefreshToken(Guid userId);

    string HashRefreshToken(string rawToken);
}
