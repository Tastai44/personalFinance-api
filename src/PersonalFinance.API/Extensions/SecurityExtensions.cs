using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PersonalFinance.API.Infrastructure;

namespace PersonalFinance.API.Extensions;

public static class SecurityExtensions
{
    public const string AuthRateLimitPolicy = "auth";

    /// <summary>
    /// Registers JWT authentication, deny-by-default authorization and login rate limiting.
    /// </summary>
    public static IServiceCollection AddSecurity(this IServiceCollection services)
    {
        // ValidateOnStart: a missing or short signing key stops the app at startup
        // with a clear message instead of failing on the first login.
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep claim names as they are in the token ("sub", "role") instead of
                // translating them to long legacy XML-namespace names.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role",
                    // The default of 5 minutes would turn a 15-minute token into a 20-minute one.
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        // Deny by default: an endpoint without [Authorize] or [AllowAnonymous] still needs a
        // valid token, so forgetting an attribute cannot expose private data.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // Slows down password guessing: a fixed number of auth requests per minute per IP address.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimitPolicy, httpContext =>
            {
                var configuration = httpContext.RequestServices.GetRequiredService<IConfiguration>();
                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 10),
                        Window = TimeSpan.FromMinutes(1)
                    });
            });
        });

        return services;
    }
}
