namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Coordinates two concurrent checkout requests after they pass the availability pre-check.
/// Registered as singleton so both HTTP scopes share the same gate instance.
/// </summary>
public sealed class CheckoutConcurrencyGate
{
    private readonly object _sync = new();
    private int _arrived;
    private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsEnabled { get; private set; }

    public int PreCheckPassesObserved { get; private set; }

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

    public async Task WaitAfterAvailabilityPreCheckAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            return;
        }

        Task waitTask;
        lock (_sync)
        {
            PreCheckPassesObserved++;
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
                    $"Checkout concurrency gate supports exactly two participants; arrived={arrival}.");
            }
        }

        await waitTask.WaitAsync(cancellationToken);
    }

    private void ResetState_NoLock()
    {
        _arrived = 0;
        PreCheckPassesObserved = 0;
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}