namespace Libravoxen.Application.Reservations;

public interface IReservationAllocationService
{
    Task<int> TryPromoteAvailableCopiesAsync(
        Guid bookId,
        DateTime utcNow,
        IReadOnlyCollection<Guid>? preferredCopyIds = null,
        CancellationToken cancellationToken = default);
}
