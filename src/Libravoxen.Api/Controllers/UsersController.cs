using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Users;
using Libravoxen.Application.Users.Dtos;
using Libravoxen.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

/// <summary>Administration of library system staff accounts.</summary>
[ApiController]
[Route("api/users")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
[Produces("application/json")]
public class UsersController(ISystemAccountService systemAccountService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<SystemAccountDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SystemAccountDto>>> List(
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        Ok(await systemAccountService.ListAsync(page, pageSize, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(SystemAccountDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SystemAccountDto>> Create(
        [FromBody] CreateSystemAccountRequest request,
        CancellationToken cancellationToken)
    {
        var account = await systemAccountService.CreateLibrarianAsync(request, cancellationToken);
        return CreatedAtAction(nameof(List), new { page = 1 }, account);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var actingUserId = AuthenticationService.GetUserId(User)
            ?? throw new InvalidOperationException("The authenticated user identifier is missing.");

        await systemAccountService.DeactivateLibrarianAsync(id, actingUserId, cancellationToken);
        return NoContent();
    }
}