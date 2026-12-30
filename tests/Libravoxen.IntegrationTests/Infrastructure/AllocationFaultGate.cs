namespace Libravoxen.IntegrationTests.Infrastructure;

public sealed class AllocationFaultGate
{
    public bool ThrowOnPromote { get; set; }
}

public sealed class FaultingReservationAllocationService(
    Libravoxen.Application.Reservations.ReservationAllocationService inner,
    AllocationFaultGate gate) : Libravoxen.Application.Reservations.IReservationAllocationService
{
    public Task<int> TryPromoteAvailableCopiesAsync(
        Guid bookId,
        DateTime utcNow,
        IReadOnlyCollection<Guid>? preferredCopyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (gate.ThrowOnPromote)
        {
            throw new InvalidOperationException("Simulated promotion failure.");
        }

        return inner.TryPromoteAvailableCopiesAsync(bookId, utcNow, preferredCopyIds, cancellationToken);
    }
}
