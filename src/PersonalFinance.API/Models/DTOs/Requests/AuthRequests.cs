namespace PersonalFinance.API.Models.DTOs.Requests;

public sealed record RegisterRequest(string Email, string Password, string DisplayName, string BaseCurrency);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);
