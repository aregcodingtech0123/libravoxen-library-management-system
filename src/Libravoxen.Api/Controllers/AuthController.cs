using Libravoxen.Application.Auth;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.Api.Infrastructure;
using Libravoxen.Infrastructure.Auth;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Libravoxen.Api.Controllers;

/// <summary>Cookie-based authentication for library staff accounts.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(
    IAuthenticationService authenticationService,
    IAntiforgery antiforgery) : ControllerBase
{
    /// <summary>Returns an antiforgery request token for state-changing API calls.</summary>
    [HttpGet("csrf-token")]
    [AllowAnonymous]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(CsrfTokenResponse), StatusCodes.Status200OK)]
    public IActionResult GetCsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenResponse { Token = tokens.RequestToken ?? string.Empty });
    }

    /// <summary>Authenticates a staff account and issues an HTTP-only session cookie.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(LibravoxenAuthenticationExtensions.LoginRateLimitPolicy)]
    [ProducesResponseType(typeof(CurrentUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserDto>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var succeeded = await authenticationService.LoginAsync(request, cancellationToken);
        if (!succeeded)
        {
            return Unauthorized(ApiProblemDetails.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                "Invalid email or password."));
        }

        var user = await authenticationService.GetCurrentUserAsync(cancellationToken);
        return user is null
            ? Unauthorized(ApiProblemDetails.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                "Invalid email or password."))
            : Ok(user);
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authenticationService.LogoutAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(CurrentUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken)
    {
        var user = await authenticationService.GetCurrentUserAsync(cancellationToken);
        return user is null ? Unauthorized() : Ok(user);
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userId = AuthenticationService.GetUserId(User)
            ?? throw new InvalidOperationException("The authenticated user identifier is missing.");

        await authenticationService.ChangePasswordAsync(userId, request, cancellationToken);
        return NoContent();
    }
}