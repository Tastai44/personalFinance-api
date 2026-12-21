using Microsoft.IdentityModel.JsonWebTokens;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Infrastructure;

/// <summary>
/// Reads the user id from the validated JWT. This is the ONLY source of a user id
/// in the application: never a route value, query string or request body.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid UserId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : throw new InvalidOperationException(
                "No authenticated user. Is this code reachable from an [AllowAnonymous] endpoint?");
}
