using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Members;
using Libravoxen.Application.Members.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

/// <summary>
/// Library member accounts. Inactive (deactivated) members remain in the system for loan history but cannot check out books.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class MembersController(IMemberService memberService) : ControllerBase
{
    /// <summary>Lists members with pagination (includes active and inactive).</summary>
    /// <param name="page">1-based page number (default 1).</param>
    /// <param name="pageSize">Items per page, 1–100 (default 20).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<MemberDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<MemberDto>>> List(
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        Ok(await memberService.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MemberDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await memberService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MemberDto>> Create(
        [FromBody] CreateMemberRequest request,
        CancellationToken cancellationToken)
    {
        var member = await memberService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, member);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MemberDto>> Update(
        Guid id,
        [FromBody] UpdateMemberRequest request,
        CancellationToken cancellationToken) =>
        Ok(await memberService.UpdateAsync(id, request, cancellationToken));

    /// <summary>
    /// Deactivates the member (soft delete). The record is retained for future loan history.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        await memberService.DeactivateAsync(id, cancellationToken);
        return NoContent();
    }
}