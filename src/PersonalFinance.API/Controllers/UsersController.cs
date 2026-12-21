using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PersonalFinance.API.Extensions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

/// <summary>
/// The current user's own profile. There is deliberately no /api/users/{id}:
/// with no id in the URL, there is no id for an attacker to change.
/// </summary>
[ApiController]
[Route("api/users/me")]
[Authorize]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserResponse>> Get(CancellationToken cancellationToken) =>
        Ok(await userService.GetCurrentAsync(cancellationToken));

    [HttpPut]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserResponse>> Update(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        Ok(await userService.UpdateProfileAsync(request, cancellationToken));

    /// <summary>Changes the password and ends every session, including this one.</summary>
    [HttpPut("password")]
    [EnableRateLimiting(SecurityExtensions.AuthRateLimitPolicy)] // a stolen token must not allow unlimited guesses
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await userService.ChangePasswordAsync(request, cancellationToken);
        return NoContent();
    }
}
