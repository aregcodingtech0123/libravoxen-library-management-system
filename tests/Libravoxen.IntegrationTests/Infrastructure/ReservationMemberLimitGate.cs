using Libravoxen.Application.Reservations;

namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Coordinates two concurrent create attempts <b>before</b> the Member-lock critical section.
/// </summary>
public sealed class ReservationMemberLimitGate : IReservationCreateGate
{
    private readonly object _sync = new();
    private int _arrived;
    private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsEnabled { get; private set; }

    public void EnableForTest()
    {
        lock (_sync)
        {
            ResetState_NoLock();
            IsEnabled = true;
        }
    }

    public void Disable()
    {
        lock (_sync)
        {
            IsEnabled = false;
            ResetState_NoLock();
        }
    }

    public async Task WaitBeforeMemberLockAsync(CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return;
        }

        Task waitTask;
        lock (_sync)
        {
            var arrival = Interlocked.Increment(ref _arrived);
            if (arrival == 1)
            {
                waitTask = _release.Task;
            }
            else if (arrival == 2)
            {
                _release.TrySetResult();
                return;
            }
            else
            {
                throw new InvalidOperationException(
                    $"Reservation create gate supports exactly two participants; arrived={arrival}.");
            }
        }

        await waitTask.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }

    private void ResetState_NoLock()
    {
        _arrived = 0;
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
