using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Models.DTOs.Responses;

/// <summary>What the outside world may see of a user. No hash, no role internals.</summary>
public sealed record UserResponse(Guid Id, string Email, string DisplayName, string BaseCurrency, DateTime CreatedAt)
{
    public static UserResponse FromEntity(User user) =>
        new(user.Id, user.Email, user.DisplayName, user.BaseCurrency, user.CreatedAt);
}

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserResponse User);
