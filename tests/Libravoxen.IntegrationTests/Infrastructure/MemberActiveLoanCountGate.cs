namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Coordinates two concurrent checkout requests after they observe the same member active loan count.
/// </summary>
public sealed class MemberActiveLoanCountGate
{
    private readonly object _sync = new();
    private int _arrived;
    private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsEnabled { get; private set; }

    public int ActiveLoanCountObservations { get; private set; }

    public int CoordinatedActiveLoanCount { get; private set; }

    public void EnableForTest(int coordinatedActiveLoanCount)
    {
        lock (_sync)
        {
            ResetState_NoLock();
            IsEnabled = true;
            CoordinatedActiveLoanCount = coordinatedActiveLoanCount;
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

    public async Task WaitAfterActiveLoanCountObservedAsync(int observedCount, CancellationToken cancellationToken)
    {
        if (!IsEnabled || observedCount != CoordinatedActiveLoanCount)
        {
            return;
        }

        Task waitTask;
        lock (_sync)
        {
            ActiveLoanCountObservations++;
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
                    $"Member active loan count gate supports exactly two participants; arrived={arrival}.");
            }
        }

        await waitTask.WaitAsync(cancellationToken);
    }

    private void ResetState_NoLock()
    {
        _arrived = 0;
        ActiveLoanCountObservations = 0;
        CoordinatedActiveLoanCount = 0;
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}