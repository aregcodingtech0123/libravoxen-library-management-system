using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

[ApiController]
[Route("api/authors")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class AuthorsController(IAuthorService authorService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuthorDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuthorDto>>> List(
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        Ok(await authorService.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AuthorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuthorDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await authorService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(AuthorDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthorDto>> Create(
        [FromBody] CreateAuthorRequest request,
        CancellationToken cancellationToken)
    {
        var author = await authorService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = author.Id }, author);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AuthorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthorDto>> Update(
        Guid id,
        [FromBody] UpdateAuthorRequest request,
        CancellationToken cancellationToken) =>
        Ok(await authorService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await authorService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}