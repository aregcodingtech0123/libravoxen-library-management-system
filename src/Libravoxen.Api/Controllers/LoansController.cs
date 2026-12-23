using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Loans.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

/// <summary>
/// Loan checkout, return, and history. Active loans have no return timestamp. Default loan period is 14 days from checkout (UTC).
/// Each member may have at most 5 active loans. Overdue is computed at read time when <c>overdueOnly=true</c> (not stored as a database column).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class LoansController(ILoanService loanService) : ControllerBase
{
    /// <summary>
    /// Lists loans with optional filters and pagination.
    /// </summary>
    /// <param name="memberId">Filter by member.</param>
    /// <param name="bookCopyId">Filter by book copy.</param>
    /// <param name="activeOnly">When true, only loans without a return date. When false, only returned loans.</param>
    /// <param name="overdueOnly">When true, only active loans past the due date (requires active loans; cannot be combined with <paramref name="activeOnly"/> = false).</param>
    /// <param name="page">1-based page number (default 1).</param>
    /// <param name="pageSize">Items per page, 1–100 (default 20).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<LoanDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<LoanDto>>> List(
        [FromQuery] Guid? memberId,
        [FromQuery] Guid? bookCopyId,
        [FromQuery] bool? activeOnly,
        [FromQuery] bool? overdueOnly,
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var filter = new LoanListFilter(memberId, bookCopyId, activeOnly, overdueOnly);
        return Ok(await loanService.ListAsync(filter, page, pageSize, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(LoanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LoanDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await loanService.GetByIdAsync(id, cancellationToken));

    /// <summary>
    /// Checks out a book copy to a member. Creates a loan with a 14-day due date. Returns 409 if the copy is already on loan or the member has 5 active loans.
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType(typeof(LoanDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LoanDto>> Checkout(
        [FromBody] CheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var loan = await loanService.CheckoutAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = loan.Id }, loan);
    }

    /// <summary>Marks a loan as returned (sets return timestamp to current UTC).</summary>
    [HttpPost("{id:guid}/return")]
    [ProducesResponseType(typeof(LoanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LoanDto>> Return(Guid id, CancellationToken cancellationToken) =>
        Ok(await loanService.ReturnAsync(id, cancellationToken));
}