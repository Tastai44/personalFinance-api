using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.API.Infrastructure;

/// <summary>Strongly typed view of the "Jwt" configuration section. Validated at startup.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>Secret for HMAC-SHA256. Comes from user-secrets or environment variables, never appsettings.json.</summary>
    [Required, MinLength(32, ErrorMessage = "Jwt:SigningKey must be at least 32 characters. Set it with dotnet user-secrets.")]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 60)]
    public int AccessTokenMinutes { get; init; } = 15;

    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 7;
}
