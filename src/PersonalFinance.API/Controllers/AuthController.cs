using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PersonalFinance.API.Extensions;
using PersonalFinance.API.Infrastructure;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

/// <summary>
/// The access token is returned in the body; the refresh token only in an httpOnly cookie
/// (see RefreshTokenCookie). Browsers send that cookie to refresh and logout by themselves.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[TrustedOrigin]
[EnableRateLimiting(SecurityExtensions.AuthRateLimitPolicy)]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    /// <summary>Creates an account and logs the user in. Sets the refresh token cookie.</summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(request, cancellationToken);
        return Created("/api/users/me", WithCookie(result));
    }

    /// <summary>Exchanges an email and password for an access token. Sets the refresh token cookie.</summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        Ok(WithCookie(await authService.LoginAsync(request, cancellationToken)));

    /// <summary>
    /// Exchanges the refresh token cookie for a new access token and a new cookie.
    /// Each refresh token works once.
    /// </summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken) =>
        Ok(WithCookie(await authService.RefreshAsync(RefreshTokenCookie.Read(Request), cancellationToken)));

    /// <summary>Revokes the refresh token and deletes its cookie. Works even after the access token has expired.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    private AuthResponse WithCookie(AuthResult result)
    {
        RefreshTokenCookie.Write(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return result.Response;
    }
}
