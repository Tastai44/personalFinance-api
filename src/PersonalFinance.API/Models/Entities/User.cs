using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Models.Entities;

public class User : IAuditable
{
    // Version 7 GUIDs are time-ordered, so new rows append to the end of the
    // primary key index instead of landing at random positions.
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>The email exactly as the user typed it (for display).</summary>
    public required string Email { get; set; }

    /// <summary>Upper-cased email used for lookups and the unique index.</summary>
    public required string NormalizedEmail { get; set; }

    /// <summary>Salted PBKDF2 hash. The plain-text password is never stored or logged.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public required string DisplayName { get; set; }

    /// <summary>ISO 4217 code, e.g. AUD. Default currency for new accounts.</summary>
    public required string BaseCurrency { get; set; }

    public UserRole Role { get; set; } = UserRole.User;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; } = [];

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
}
