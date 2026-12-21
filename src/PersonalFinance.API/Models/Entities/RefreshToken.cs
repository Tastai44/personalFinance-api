namespace PersonalFinance.API.Models.Entities;

/// <summary>
/// One row per issued refresh token. Rows are revoked, not deleted, so that
/// a stolen token being replayed after rotation can be detected.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    /// <summary>SHA-256 of the token. A database leak does not reveal usable tokens.</summary>
    public required string TokenHash { get; init; }

    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    public DateTime? RevokedAt { get; set; }

    /// <summary>The token that replaced this one during rotation.</summary>
    public Guid? ReplacedByTokenId { get; set; }
}
