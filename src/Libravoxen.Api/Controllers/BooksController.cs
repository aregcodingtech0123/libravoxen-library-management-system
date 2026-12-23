using Libravoxen.Application.Books;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

/// <summary>Book catalog and physical copy management.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class BooksController(IBookService bookService) : ControllerBase
{
    /// <summary>
    /// Lists books with pagination. Each book includes <see cref="BookDto.CopyCount"/> (total copies, not limited by page size).
    /// </summary>
    /// <param name="page">1-based page number (default 1).</param>
    /// <param name="pageSize">Items per page, 1–100 (default 20).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<BookDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<BookDto>>> List(
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        Ok(await bookService.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(BookDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await bookService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(BookDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BookDto>> Create(
        [FromBody] CreateBookRequest request,
        CancellationToken cancellationToken)
    {
        var book = await bookService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = book.Id }, book);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(BookDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookDto>> Update(
        Guid id,
        [FromBody] UpdateBookRequest request,
        CancellationToken cancellationToken) =>
        Ok(await bookService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await bookService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Lists all copies for a book.</summary>
    [HttpGet("{bookId:guid}/copies")]
    [ProducesResponseType(typeof(IReadOnlyList<BookCopyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BookCopyDto>>> GetCopies(
        Guid bookId,
        CancellationToken cancellationToken) =>
        Ok(await bookService.GetCopiesAsync(bookId, cancellationToken));

    [HttpPost("{bookId:guid}/copies")]
    [ProducesResponseType(typeof(BookCopyDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookCopyDto>> AddCopy(
        Guid bookId,
        [FromBody] CreateBookCopyRequest request,
        CancellationToken cancellationToken)
    {
        var copy = await bookService.AddCopyAsync(bookId, request, cancellationToken);
        return CreatedAtAction(nameof(GetCopies), new { bookId }, copy);
    }
}