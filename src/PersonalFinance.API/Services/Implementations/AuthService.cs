using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Data.Seed;
using PersonalFinance.API.Exceptions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class AuthService(
    ApplicationDbContext db,
    IPasswordHasher<User> passwordHasher,
    ITokenService tokenService,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    // Same text for "unknown email" and "wrong password", so an attacker
    // cannot use the login form to find out who has an account.
    private const string InvalidCredentials = "Invalid email or password.";
    private const string InvalidRefreshToken = "The refresh token is invalid or has expired. Please log in again.";
    private const int MaxRefreshTokenLength = 256;

    // Verified against when the email is unknown; see LoginAsync.
    private static readonly string DummyPasswordHash =
        new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString());

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var normalizedEmail = User.NormalizeEmail(request.Email);

        // Friendly early check. The unique index is the actual guarantee.
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            throw EmailTaken();
        }

        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            BaseCurrency = request.BaseCurrency
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        db.Categories.AddRange(DefaultCategories.CreateFor(user.Id));

        var response = IssueTokens(user);

        try
        {
            // User, default categories and refresh token: one transaction, all or nothing.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Two simultaneous registrations both passed the check above; the index stopped the second.
            throw EmailTaken();
        }

        // CreatedAt was set during SaveChanges, so map the user afterwards.
        return response with { Response = response.Response with { User = UserResponse.FromEntity(user) } };
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var normalizedEmail = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null)
        {
            // Hashing is deliberately slow. Doing the same work here means the response
            // time does not reveal that the email is unknown.
            passwordHasher.VerifyHashedPassword(null!, DummyPasswordHash, request.Password);
            throw new UnauthorizedException(InvalidCredentials);
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            throw new UnauthorizedException(InvalidCredentials);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // The hash was made with older, weaker settings. Upgrade it while we have the password.
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        // Expired tokens are useless, even for spotting theft. Without this the table only grows.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        var response = IssueTokens(user);
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        // No cookie, or one far longer than any token we issue: not worth a database query.
        if (!IsPlausibleToken(refreshToken))
        {
            throw new UnauthorizedException(InvalidRefreshToken);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var tokenHash = tokenService.HashRefreshToken(refreshToken);

        var current = await db.RefreshTokens
            .AsNoTracking()
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (current is null || current.ExpiresAt <= now)
        {
            throw new UnauthorizedException(InvalidRefreshToken);
        }

        if (current.RevokedAt is not null)
        {
            // Already exchanged for a newer token, so two parties hold it. Either the client has a
            // bug or the token was stolen; we cannot tell which, so end every session.
            // A token revoked by logout or a password change has no replacement. Seeing it again is
            // normal: another device has not noticed yet. It is refused, but other sessions go on.
            if (current.ReplacedByTokenId is not null)
            {
                logger.LogWarning("Used refresh token replayed for user {UserId}; revoking all sessions", current.UserId);
                await RevokeAllAsync(db, current.UserId, now, cancellationToken);
            }

            throw new UnauthorizedException(InvalidRefreshToken);
        }

        // Rotation: insert the new token and revoke the old one, both or neither.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var (rawToken, replacement) = tokenService.CreateRefreshToken(current.UserId);
        db.RefreshTokens.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);

        // "WHERE revoked_at IS NULL" makes this safe when the same token is sent twice at once:
        // only one request can change the row, the other updates 0 rows and is rejected.
        var revoked = await db.RefreshTokens
            .Where(t => t.Id == current.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.ReplacedByTokenId, replacement.Id),
                cancellationToken);

        if (revoked == 0)
        {
            // Disposing the uncommitted transaction rolls back the insert.
            throw new UnauthorizedException(InvalidRefreshToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return BuildResponse(current.User, rawToken, replacement);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        // Without a token there is no session to end. Still a successful logout.
        if (!IsPlausibleToken(refreshToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var tokenHash = tokenService.HashRefreshToken(refreshToken);

        // Unknown or already revoked tokens update 0 rows. That is still a successful logout.
        await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    /// <summary>Ends every session of a user. Also used when the password changes.</summary>
    internal static Task<int> RevokeAllAsync(
        ApplicationDbContext db, Guid userId, DateTime now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);

    /// <summary>Adds a new refresh token to the DbContext. The caller must call SaveChangesAsync.</summary>
    private static bool IsPlausibleToken([NotNullWhen(true)] string? refreshToken) =>
        !string.IsNullOrEmpty(refreshToken) && refreshToken.Length <= MaxRefreshTokenLength;

    private AuthResult IssueTokens(User user)
    {
        var (rawToken, entity) = tokenService.CreateRefreshToken(user.Id);
        db.RefreshTokens.Add(entity);
        return BuildResponse(user, rawToken, entity);
    }

    private AuthResult BuildResponse(User user, string rawRefreshToken, RefreshToken refreshToken)
    {
        var (accessToken, expiresAt) = tokenService.CreateAccessToken(user);
        return new AuthResult(
            new AuthResponse(accessToken, expiresAt, UserResponse.FromEntity(user)),
            rawRefreshToken,
            refreshToken.ExpiresAt);
    }

    private static ConflictException EmailTaken() => new("An account with this email already exists.");
}
