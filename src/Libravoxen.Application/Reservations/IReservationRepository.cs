using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Reservations;

public interface IReservationRepository
{
    Task<Reservation> CreatePendingReservationAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default);

    Task<Reservation> CreatePendingInCurrentTransactionAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default);

    Task<int> CountActiveReservationsForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<Reservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PagedList<Reservation>> ListAsync(
        ReservationListFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<int> CountLowerPendingTicketsAsync(
        Guid bookId,
        long queueTicket,
        CancellationToken cancellationToken = default);

    Task<bool> HasReservationsForBookAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task<bool> HasReservationsForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Reservation>> GetPendingQueueForBookAsync(
        Guid bookId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetLendableCopyIdsForBookAsync(
        Guid bookId,
        CancellationToken cancellationToken = default);

    Task PromoteToReadyForPickupAsync(
        Guid reservationId,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default);

    Task PromoteInCurrentTransactionAsync(
        Reservation reservation,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default);

    Task CancelAsync(
        Guid reservationId,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default);

    Task<Reservation> CancelInCurrentTransactionAsync(
        Guid reservationId,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default);

    Task ExpireAsync(
        Guid reservationId,
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<(Guid BookId, Guid BookCopyId)>> ExpireOverdueInCurrentTransactionAsync(
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default);

    Task CancelAllActiveForMemberAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<(Guid BookId, Guid BookCopyId)>> CancelAllActiveInCurrentTransactionAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default);

    Task RemoveCounterIfExistsAsync(Guid bookId, CancellationToken cancellationToken = default);
}
