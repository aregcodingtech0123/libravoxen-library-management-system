namespace Libravoxen.Application.Reservations;

/// <summary>
/// Test-only coordination before the serialized Member-lock critical section.
/// Production uses <see cref="NoOpReservationCreateGate"/>.
/// </summary>
public interface IReservationCreateGate
{
    Task WaitBeforeMemberLockAsync(CancellationToken cancellationToken = default);
}

public sealed class NoOpReservationCreateGate : IReservationCreateGate
{
    public Task WaitBeforeMemberLockAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
