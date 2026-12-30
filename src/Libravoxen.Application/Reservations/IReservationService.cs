using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Reservations.Dtos;

namespace Libravoxen.Application.Reservations;

public interface IReservationService
{
    Task<ReservationDto> CreateAsync(
        CreateStaffReservationRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken = default);

    Task<ReservationDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PagedResult<ReservationDto>> ListAsync(
        ReservationListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReservationDto> CancelAsync(
        Guid reservationId,
        CancelReservationRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken = default);

    Task<ExpirySweepResultDto> ExpireOverdueAsync(
        Guid staffUserId,
        CancellationToken cancellationToken = default);
}
