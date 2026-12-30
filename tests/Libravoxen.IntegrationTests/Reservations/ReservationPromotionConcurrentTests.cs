using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

[Collection("Reservation Promotion Concurrent")]
public class ReservationPromotionConcurrentTests : IClassFixture<ConcurrentReservationPromotionWebApplicationFactory>
{
    private readonly ConcurrentReservationPromotionWebApplicationFactory _factory;

    public ReservationPromotionConcurrentTests(ConcurrentReservationPromotionWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ConcurrentPromoteSameBookCopy_OneReadyOneConflict_NoDuplicateAssignment()
    {
        Guid r1Id;
        Guid r2Id;
        Guid bookId;
        Guid copyId;
        var readyAt = DateTime.UtcNow;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            bookId = seed1.Books[0].Id;
            copyId = seed1.Copies[0].Id;

            var r1 = await repository.CreatePendingReservationAsync(
                seed1.Member.Id,
                bookId,
                seed1.CreatedByUserId);
            var r2 = await repository.CreatePendingReservationAsync(
                seed2.Member.Id,
                bookId,
                seed2.CreatedByUserId);
            r1Id = r1.Id;
            r2Id = r2.Id;
        }

        _factory.PromotionGate.EnableForTest();
        try
        {
            var outcomes = await Task.WhenAll(
                PromoteOnIndependentScopeAsync(r1Id, copyId, readyAt),
                PromoteOnIndependentScopeAsync(r2Id, copyId, readyAt));

            Assert.Equal(2, _factory.PromotionGate.PromoteAttemptsObserved);
            Assert.Contains(1, outcomes);
            Assert.Contains(-1, outcomes);
        }
        finally
        {
            _factory.PromotionGate.Disable();
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var readyForCopy = await db.Reservations
                .Where(r => r.BookCopyId == copyId && r.Status == ReservationStatus.ReadyForPickup)
                .ToListAsync();

            Assert.Single(readyForCopy);
            Assert.True(readyForCopy[0].Id == r1Id || readyForCopy[0].Id == r2Id);

            var otherId = readyForCopy[0].Id == r1Id ? r2Id : r1Id;
            var loser = await db.Reservations.SingleAsync(r => r.Id == otherId);
            Assert.Equal(ReservationStatus.Pending, loser.Status);
            Assert.Null(loser.BookCopyId);
        }
    }

    [Fact]
    public async Task ConcurrentTryPromoteAvailableCopies_SameCopy_LeavesSingleReadyAssignment()
    {
        Guid bookId;
        Guid copyId;
        Guid r1Id;
        Guid r2Id;
        var now = DateTime.UtcNow;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            bookId = seed1.Books[0].Id;
            copyId = seed1.Copies[0].Id;
            r1Id = (await repository.CreatePendingReservationAsync(
                seed1.Member.Id, bookId, seed1.CreatedByUserId)).Id;
            r2Id = (await repository.CreatePendingReservationAsync(
                seed2.Member.Id, bookId, seed2.CreatedByUserId)).Id;
        }

        _factory.PromotionGate.EnableForTest();
        try
        {
            var outcomes = await Task.WhenAll(
                PromoteViaAllocationOnIndependentScopeAsync(bookId, now),
                PromoteViaAllocationOnIndependentScopeAsync(bookId, now));

            Assert.Equal(2, _factory.PromotionGate.PromoteAttemptsObserved);
            Assert.Contains(true, outcomes);
        }
        finally
        {
            _factory.PromotionGate.Disable();
        }

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var readyForCopy = await verifyDb.Reservations
            .Where(r => r.BookCopyId == copyId && r.Status == ReservationStatus.ReadyForPickup)
            .ToListAsync();
        Assert.Single(readyForCopy);
        Assert.True(readyForCopy[0].Id == r1Id || readyForCopy[0].Id == r2Id);
        var pendingCount = await verifyDb.Reservations.CountAsync(
            r => (r.Id == r1Id || r.Id == r2Id) && r.Status == ReservationStatus.Pending);
        Assert.Equal(1, pendingCount);
    }

    private async Task<bool> PromoteViaAllocationOnIndependentScopeAsync(Guid bookId, DateTime utcNow)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
        var allocation = scope.ServiceProvider.GetRequiredService<IReservationAllocationService>();

        try
        {
            await coordinator.ExecuteInTransactionAsync(
                ct => allocation.TryPromoteAvailableCopiesAsync(bookId, utcNow, cancellationToken: ct),
                useWriteLockIsolation: true);
            return true;
        }
        catch (Exception ex) when (ex is ConflictException or DbUpdateConcurrencyException)
        {
            return false;
        }
    }

  /// <returns>1 when promotion committed; -1 when <see cref="ConflictException"/>; other exceptions propagate.</returns>
    private async Task<int> PromoteOnIndependentScopeAsync(Guid reservationId, Guid bookCopyId, DateTime readyAtUtc)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();

        try
        {
            await coordinator.ExecuteInTransactionAsync(
                async ct =>
                {
                    var reservation = await repository.GetByIdAsync(reservationId, ct)
                        ?? throw new InvalidOperationException($"Reservation '{reservationId}' was not found.");
                    await repository.PromoteInCurrentTransactionAsync(reservation, bookCopyId, readyAtUtc, ct);
                },
                useWriteLockIsolation: true);
            return 1;
        }
        catch (ConflictException)
        {
            return -1;
        }
    }
}