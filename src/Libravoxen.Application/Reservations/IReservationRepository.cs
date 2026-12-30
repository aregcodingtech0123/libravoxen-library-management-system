using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Reservations;

public interface IReservationRepository
{
    Task<Reservation> CreatePendingReservationAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default);

    Task<int> CountActiveReservationsForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<Reservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasReservationsForBookAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task<bool> HasReservationsForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default);

    Task PromoteToReadyForPickupAsync(
        Guid reservationId,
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

    Task ExpireAsync(
        Guid reservationId,
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default);

    Task CancelAllActiveForMemberAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default);
}
