using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Repositories;

namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Test-only decorator that synchronizes two concurrent promotion flows before persistence.
/// </summary>
public sealed class GatedReservationRepository(
    ReservationRepository inner,
    ReservationPromotionConcurrencyGate gate) : IReservationRepository
{
    public Task<Reservation> CreatePendingReservationAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default) =>
        inner.CreatePendingReservationAsync(memberId, bookId, createdByUserId, cancellationToken);

    public Task<Reservation> CreatePendingInCurrentTransactionAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default) =>
        inner.CreatePendingInCurrentTransactionAsync(memberId, bookId, createdByUserId, cancellationToken);

    public Task<int> CountActiveReservationsForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default) =>
        inner.CountActiveReservationsForMemberAsync(memberId, cancellationToken);

    public Task<Reservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        inner.GetByIdAsync(id, cancellationToken);

    public Task<PagedList<Reservation>> ListAsync(
        ReservationListFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        inner.ListAsync(filter, skip, take, cancellationToken);

    public Task<int> CountLowerPendingTicketsAsync(
        Guid bookId,
        long queueTicket,
        CancellationToken cancellationToken = default) =>
        inner.CountLowerPendingTicketsAsync(bookId, queueTicket, cancellationToken);

    public Task<bool> HasReservationsForBookAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        inner.HasReservationsForBookAsync(bookId, cancellationToken);

    public Task<bool> HasReservationsForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        inner.HasReservationsForBookCopyAsync(bookCopyId, cancellationToken);

    public Task<IReadOnlyList<Reservation>> GetPendingQueueForBookAsync(
        Guid bookId,
        CancellationToken cancellationToken = default) =>
        inner.GetPendingQueueForBookAsync(bookId, cancellationToken);

    public Task<IReadOnlyList<Guid>> GetLendableCopyIdsForBookAsync(
        Guid bookId,
        CancellationToken cancellationToken = default) =>
        inner.GetLendableCopyIdsForBookAsync(bookId, cancellationToken);

    public Task PromoteToReadyForPickupAsync(
        Guid reservationId,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.PromoteToReadyForPickupAsync(reservationId, bookCopyId, readyAtUtc, cancellationToken);

    public async Task PromoteInCurrentTransactionAsync(
        Reservation reservation,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default)
    {
        await gate.WaitBeforePromoteSaveAsync(cancellationToken);
        await inner.PromoteInCurrentTransactionAsync(reservation, bookCopyId, readyAtUtc, cancellationToken);
    }

    public Task CancelAsync(
        Guid reservationId,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.CancelAsync(reservationId, cancelledBy, cancelledByUserId, cancellationReason, cancelledAtUtc, cancellationToken);

    public Task<Reservation> CancelInCurrentTransactionAsync(
        Guid reservationId,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.CancelInCurrentTransactionAsync(
            reservationId,
            cancelledBy,
            cancelledByUserId,
            cancellationReason,
            cancelledAtUtc,
            cancellationToken);

    public Task ExpireAsync(
        Guid reservationId,
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.ExpireAsync(reservationId, expiredByUserId, expiredAtUtc, cancellationToken);

    public Task<IReadOnlyList<(Guid BookId, Guid BookCopyId)>> ExpireOverdueInCurrentTransactionAsync(
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.ExpireOverdueInCurrentTransactionAsync(expiredByUserId, expiredAtUtc, cancellationToken);

    public Task CancelAllActiveForMemberAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.CancelAllActiveForMemberAsync(memberId, cancelledAtUtc, cancellationToken);

    public Task<IReadOnlyList<(Guid BookId, Guid BookCopyId)>> CancelAllActiveInCurrentTransactionAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default) =>
        inner.CancelAllActiveInCurrentTransactionAsync(memberId, cancelledAtUtc, cancellationToken);

    public Task RemoveCounterIfExistsAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        inner.RemoveCounterIfExistsAsync(bookId, cancellationToken);
}