using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Models.DTOs.Responses;

/// <summary>What the outside world may see of a user. No hash, no role internals.</summary>
public sealed record UserResponse(Guid Id, string Email, string DisplayName, string BaseCurrency, DateTime CreatedAt)
{
    public static UserResponse FromEntity(User user) =>
        new(user.Id, user.Email, user.DisplayName, user.BaseCurrency, user.CreatedAt);
}

/// <summary>
/// What login, register and refresh return in the body. The refresh token is not in it:
/// it travels only in an httpOnly cookie, out of reach of the page's JavaScript.
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    UserResponse User);

/// <summary>
/// What AuthService gives the controller: the body, plus the refresh token that the
/// controller puts in the cookie. Never returned to a client as it is.
/// </summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTime RefreshTokenExpiresAt);
