using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using PersonalFinance.API.Infrastructure;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Services.Implementations;

namespace PersonalFinance.UnitTests;

public class TokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TokenService _service = new(
        Options.Create(new JwtOptions
        {
            Issuer = "issuer",
            Audience = "audience",
            SigningKey = "unit-tests-only-signing-key-0123456789",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        }),
        new FakeTimeProvider(Now));

    [Fact]
    public void AccessToken_IdentifiesUser_ExpiresOnTime_AndHoldsNoPersonalData()
    {
        var user = new User { Email = "a@b.com", NormalizedEmail = "A@B.COM", DisplayName = "A", BaseCurrency = "AUD" };

        var (token, expiresAt) = _service.CreateAccessToken(user);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal("User", jwt.GetClaim("role").Value);
        Assert.Equal(Now.UtcDateTime.AddMinutes(15), expiresAt);
        Assert.Equal(expiresAt, jwt.ValidTo);
        Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains('@'));
    }

    [Fact]
    public void RefreshToken_IsRandom_AndEntityHoldsOnlyItsHash()
    {
        var userId = Guid.NewGuid();

        var (raw1, entity) = _service.CreateRefreshToken(userId);
        var (raw2, _) = _service.CreateRefreshToken(userId);

        Assert.NotEqual(raw1, raw2);
        Assert.Equal(_service.HashRefreshToken(raw1), entity.TokenHash);
        Assert.Equal(64, entity.TokenHash.Length);
        Assert.Equal(Now.UtcDateTime.AddDays(7), entity.ExpiresAt);
    }
}
