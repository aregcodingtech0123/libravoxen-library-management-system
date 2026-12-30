using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Libravoxen.Api.Controllers;

/// <summary>
/// Staff reservation queue: create, list, cancel, and staff-triggered expiry sweep.
/// Actor IDs are taken from the authenticated principal, never from the request body.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthorizationPolicies.LibraryStaff)]
[Produces("application/json")]
public class ReservationsController(IReservationService reservationService) : ControllerBase
{
    /// <summary>Lists reservations with optional member, book, and status filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ReservationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ReservationDto>>> List(
        [FromQuery] Guid? memberId,
        [FromQuery] Guid? bookId,
        [FromQuery] ReservationStatus? status,
        [FromQuery] int page = PaginationValidator.DefaultPage,
        [FromQuery] int pageSize = PaginationValidator.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var filter = new ReservationListFilter(memberId, bookId, status);
        return Ok(await reservationService.ListAsync(filter, page, pageSize, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ReservationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReservationDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await reservationService.GetByIdAsync(id, cancellationToken));

    /// <summary>
    /// Creates a staff reservation. Returns 409 when the member is inactive, the title has no copies,
    /// the member already holds this title, or the member is at the active reservation limit.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ReservationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ReservationDto>> Create(
        [FromBody] CreateStaffReservationRequest request,
        CancellationToken cancellationToken)
    {
        var reservation = await reservationService.CreateAsync(request, RequireStaffUserId(), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = reservation.Id }, reservation);
    }

    /// <summary>Expires overdue ReadyForPickup holds and promotes the next eligible waiters (DR-009).</summary>
    [HttpPost("expiry-sweep")]
    [ProducesResponseType(typeof(ExpirySweepResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ExpirySweepResultDto>> ExpireOverdue(CancellationToken cancellationToken) =>
        Ok(await reservationService.ExpireOverdueAsync(RequireStaffUserId(), cancellationToken));

    /// <summary>
    /// Cancels a pending or ready reservation. Repeated cancellation of an already cancelled reservation
    /// returns 200 with the original audit fields unchanged (Option A).
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(ReservationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservationDto>> Cancel(
        Guid id,
        [FromBody] CancelReservationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await reservationService.CancelAsync(id, request, RequireStaffUserId(), cancellationToken));

    private Guid RequireStaffUserId() =>
        AuthenticationService.GetUserId(User)
            ?? throw new InvalidOperationException("The authenticated user identifier is missing.");
}
