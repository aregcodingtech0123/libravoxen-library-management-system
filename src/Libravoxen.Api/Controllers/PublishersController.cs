using Libravoxen.Application.Catalog.Publishers;
using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

[ApiController]
[Route("api/publishers")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class PublishersController(IPublisherService publisherService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PublisherDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PublisherDto>>> List(
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        Ok(await publisherService.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PublisherDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublisherDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await publisherService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(PublisherDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PublisherDto>> Create(
        [FromBody] CreatePublisherRequest request,
        CancellationToken cancellationToken)
    {
        var publisher = await publisherService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = publisher.Id }, publisher);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(PublisherDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PublisherDto>> Update(
        Guid id,
        [FromBody] UpdatePublisherRequest request,
        CancellationToken cancellationToken) =>
        Ok(await publisherService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await publisherService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}