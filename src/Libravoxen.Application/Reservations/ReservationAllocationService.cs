using Libravoxen.Application.Common.Transactions;

namespace Libravoxen.Application.Reservations;

public sealed class ReservationAllocationService(
    IReservationRepository reservationRepository,
    ILibravoxenTransactionCoordinator transactionCoordinator) : IReservationAllocationService
{
    public async Task<int> TryPromoteAvailableCopiesAsync(
        Guid bookId,
        DateTime utcNow,
        IReadOnlyCollection<Guid>? preferredCopyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (!transactionCoordinator.HasActiveTransaction)
        {
            throw new InvalidOperationException(
                "TryPromoteAvailableCopiesAsync must execute within an active host transaction.");
        }

        var pendingQueue = await reservationRepository.GetPendingQueueForBookAsync(bookId, cancellationToken);
        if (pendingQueue.Count == 0)
        {
            return 0;
        }

        var lendableCopies = await reservationRepository.GetLendableCopyIdsForBookAsync(bookId, cancellationToken);
        if (lendableCopies.Count == 0)
        {
            return 0;
        }

        var orderedCopies = OrderCopiesWithPreference(lendableCopies, preferredCopyIds);
        var copyIndex = 0;
        var promotedCount = 0;

        foreach (var candidate in pendingQueue)
        {
            if (copyIndex >= orderedCopies.Count)
            {
                break;
            }

            if (candidate.Member is not { IsActive: true })
            {
                continue;
            }

            var copyId = orderedCopies[copyIndex++];
            await reservationRepository.PromoteInCurrentTransactionAsync(
                candidate,
                copyId,
                utcNow,
                cancellationToken);
            promotedCount++;
        }

        return promotedCount;
    }

    private static List<Guid> OrderCopiesWithPreference(
        IReadOnlyList<Guid> lendableCopies,
        IReadOnlyCollection<Guid>? preferredCopyIds)
    {
        if (preferredCopyIds is null || preferredCopyIds.Count == 0)
        {
            return [.. lendableCopies];
        }

        var lendableSet = lendableCopies.ToHashSet();
        var ordered = new List<Guid>(lendableCopies.Count);
        var seen = new HashSet<Guid>();

        foreach (var preferredId in preferredCopyIds)
        {
            if (lendableSet.Contains(preferredId) && seen.Add(preferredId))
            {
                ordered.Add(preferredId);
            }
        }

        foreach (var copyId in lendableCopies)
        {
            if (seen.Add(copyId))
            {
                ordered.Add(copyId);
            }
        }

        return ordered;
    }
}
