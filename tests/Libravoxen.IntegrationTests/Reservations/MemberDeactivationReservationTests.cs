using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class MemberDeactivationReservationTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public MemberDeactivationReservationTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DeactivateAsync_WhenNoReservations_SetsInactive()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var members = scope.ServiceProvider.GetRequiredService<IMemberService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 0);

        await members.DeactivateAsync(seed.Member.Id);

        var member = await db.Members.AsNoTracking().SingleAsync(m => m.Id == seed.Member.Id);
        Assert.False(member.IsActive);
        Assert.Equal(0, await db.Reservations.CountAsync(r => r.MemberId == seed.Member.Id));
    }

    [Fact]
    public async Task DeactivateAsync_CancelsPendingAndReady_PreservesAssignedCopy_PromotesWaiter()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var members = scope.ServiceProvider.GetRequiredService<IMemberService>();
        var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 2);
        var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
        var copy1 = seed1.Copies[0].Id;
        var book1 = seed1.Books[0].Id;
        var book2 = seed1.Books[1].Id;

        var ready = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed1.Member.Id, book1), seed1.CreatedByUserId);
        Assert.Equal(ReservationStatus.ReadyForPickup, ready.Status);

        var pendingSameBook = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed2.Member.Id, book1), seed2.CreatedByUserId);
        Assert.Equal(ReservationStatus.Pending, pendingSameBook.Status);

        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = seed2.Member.Id,
            BookCopyId = seed1.Copies[1].Id,
            CheckedOutAtUtc = DateTime.UtcNow.AddDays(-1),
            DueAtUtc = DateTime.UtcNow.AddDays(13)
        });
        await db.SaveChangesAsync();

        var pendingOtherBook = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed1.Member.Id, book2), seed1.CreatedByUserId);
        Assert.Equal(ReservationStatus.Pending, pendingOtherBook.Status);

        await members.DeactivateAsync(seed1.Member.Id);

        var deactivated = await db.Members.AsNoTracking().SingleAsync(m => m.Id == seed1.Member.Id);
        Assert.False(deactivated.IsActive);

        var cancelledReady = await reservations.GetByIdAsync(ready.Id);
        Assert.Equal(ReservationStatus.Cancelled, cancelledReady.Status);
        Assert.Equal(ReservationTransitionValidator.SystemActor, cancelledReady.CancelledBy);
        Assert.Null(cancelledReady.CancelledByUserId);
        Assert.Equal("MemberDeactivated", cancelledReady.CancellationReason);
        Assert.Null(cancelledReady.BookCopyId);
        Assert.Equal(copy1, cancelledReady.AssignedBookCopyId);

        var cancelledPending = await reservations.GetByIdAsync(pendingOtherBook.Id);
        Assert.Equal(ReservationStatus.Cancelled, cancelledPending.Status);
        Assert.Equal("MemberDeactivated", cancelledPending.CancellationReason);

        var promoted = await reservations.GetByIdAsync(pendingSameBook.Id);
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted.Status);
        Assert.Equal(copy1, promoted.BookCopyId);

        Assert.Equal(
            0,
            await db.Reservations.CountAsync(r =>
                r.MemberId == seed1.Member.Id
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup)));
    }

    [Fact]
    public async Task DeactivateAsync_SkipsInactiveWaiter_PromotesNextEligible()
    {
        Guid holderId;
        Guid inactiveWaiterId;
        Guid activeWaiterId;
        Guid copyId;
        Guid readyId;

        using (var setup = _factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var reservations = setup.ServiceProvider.GetRequiredService<IReservationService>();
            var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            var seed3 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            holderId = seed1.Member.Id;
            copyId = seed1.Copies[0].Id;
            var ready = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed1.Member.Id, seed1.Books[0].Id), seed1.CreatedByUserId);
            var waiterInactive = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed2.Member.Id, seed1.Books[0].Id), seed2.CreatedByUserId);
            var waiterActive = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed3.Member.Id, seed1.Books[0].Id), seed3.CreatedByUserId);
            readyId = ready.Id;
            inactiveWaiterId = waiterInactive.Id;
            activeWaiterId = waiterActive.Id;
            Assert.Equal(ReservationStatus.Pending, waiterInactive.Status);
            Assert.Equal(ReservationStatus.Pending, waiterActive.Status);

            var inactiveMember = await db.Members.SingleAsync(m => m.Id == seed2.Member.Id);
            inactiveMember.IsActive = false;
            await db.SaveChangesAsync();
        }

        using (var act = _factory.Services.CreateScope())
        {
            var members = act.ServiceProvider.GetRequiredService<IMemberService>();
            await members.DeactivateAsync(holderId);
        }

        using var verify = _factory.Services.CreateScope();
        var reservationsVerify = verify.ServiceProvider.GetRequiredService<IReservationService>();
        var skipped = await reservationsVerify.GetByIdAsync(inactiveWaiterId);
        Assert.Equal(ReservationStatus.Pending, skipped.Status);
        var promoted = await reservationsVerify.GetByIdAsync(activeWaiterId);
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted.Status);
        Assert.Equal(copyId, promoted.BookCopyId);
        var cancelled = await reservationsVerify.GetByIdAsync(readyId);
        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Equal(copyId, cancelled.AssignedBookCopyId);
    }

    [Fact]
    public async Task DeactivateAsync_WhenRepeated_IsIdempotent()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var members = scope.ServiceProvider.GetRequiredService<IMemberService>();
        var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
        var bookId = seed1.Books[0].Id;

        var ready = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed1.Member.Id, bookId), seed1.CreatedByUserId);
        var waiter = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed2.Member.Id, bookId), seed2.CreatedByUserId);

        await members.DeactivateAsync(seed1.Member.Id);
        var first = await reservations.GetByIdAsync(ready.Id);
        var firstWaiter = await reservations.GetByIdAsync(waiter.Id);

        await members.DeactivateAsync(seed1.Member.Id);
        var second = await reservations.GetByIdAsync(ready.Id);
        var secondWaiter = await reservations.GetByIdAsync(waiter.Id);

        Assert.Equal(first.CancelledAtUtc, second.CancelledAtUtc);
        Assert.Equal(first.CancelledByUserId, second.CancelledByUserId);
        Assert.Equal(first.CancellationReason, second.CancellationReason);
        Assert.Equal(first.AssignedBookCopyId, second.AssignedBookCopyId);
        Assert.Equal(firstWaiter.Status, secondWaiter.Status);
        Assert.Equal(firstWaiter.BookCopyId, secondWaiter.BookCopyId);
        Assert.Equal(1, await db.Reservations.CountAsync(r => r.BookCopyId == first.AssignedBookCopyId));
    }
}

public class MemberDeactivationRollbackTests : IClassFixture<FaultingReservationAllocationWebApplicationFactory>
{
    private readonly FaultingReservationAllocationWebApplicationFactory _factory;

    public MemberDeactivationRollbackTests(FaultingReservationAllocationWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DeactivateAsync_WhenPromotionFails_RollsBackMemberAndHold()
    {
        Guid memberId;
        Guid reservationId;
        Guid copyId;
        using (var setup = _factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var reservations = setup.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            memberId = seed.Member.Id;
            var created = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
                seed.CreatedByUserId);
            reservationId = created.Id;
            copyId = created.BookCopyId!.Value;
        }

        _factory.Fault.ThrowOnPromote = true;
        try
        {
            using var scope = _factory.Services.CreateScope();
            var members = scope.ServiceProvider.GetRequiredService<IMemberService>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => members.DeactivateAsync(memberId));
        }
        finally
        {
            _factory.Fault.ThrowOnPromote = false;
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var member = await verifyDb.Members.SingleAsync(m => m.Id == memberId);
        Assert.True(member.IsActive);
        var row = await verifyDb.Reservations.SingleAsync(r => r.Id == reservationId);
        Assert.Equal(ReservationStatus.ReadyForPickup, row.Status);
        Assert.Equal(copyId, row.BookCopyId);
    }
}

[Collection("Reservation Promotion Concurrent")]
public class MemberDeactivationConcurrencyTests : IClassFixture<ConcurrentReservationWebApplicationFactory>
{
    private readonly ConcurrentReservationWebApplicationFactory _factory;

    public MemberDeactivationConcurrencyTests(ConcurrentReservationWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ConcurrentDeactivateAndCreate_LeavesNoActiveReservationForInactiveMember()
    {
        Guid memberId;
        Guid staffId;
        Guid existingBookId;
        Guid extraBookId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 2);
            memberId = seed.Member.Id;
            staffId = seed.CreatedByUserId;
            existingBookId = seed.Books[0].Id;
            extraBookId = seed.Books[1].Id;
            var created = await reservations.CreateAsync(
                new CreateStaffReservationRequest(memberId, existingBookId), staffId);
            Assert.Equal(ReservationStatus.ReadyForPickup, created.Status);
        }

        _factory.Gate.EnableForTest();
        try
        {
            await Task.WhenAll(
                DeactivateOnIndependentScopeAsync(memberId),
                CreateOnIndependentScopeAsync(memberId, extraBookId, staffId));
        }
        finally
        {
            _factory.Gate.Disable();
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var member = await verifyDb.Members.SingleAsync(m => m.Id == memberId);
        Assert.False(member.IsActive);
        var activeCount = await verifyDb.Reservations.CountAsync(r =>
            r.MemberId == memberId
            && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup));
        Assert.Equal(0, activeCount);
    }

    private async Task DeactivateOnIndependentScopeAsync(Guid memberId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var members = scope.ServiceProvider.GetRequiredService<IMemberService>();
        await members.DeactivateAsync(memberId);
    }

    private async Task CreateOnIndependentScopeAsync(Guid memberId, Guid bookId, Guid staffId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
        try
        {
            await reservations.CreateAsync(new CreateStaffReservationRequest(memberId, bookId), staffId);
        }
        catch (ConflictException)
        {
            // Deactivation won; create observed inactive member (DR-020).
        }
    }
}

public class BookReservationDeletionTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public BookReservationDeletionTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DeleteAsync_WhenReservationHistoryExists_ThrowsConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var books = scope.ServiceProvider.GetRequiredService<IBookService>();
        var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var created = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);
        await reservations.CancelAsync(
            created.Id,
            new CancelReservationRequest("keep history"),
            seed.CreatedByUserId);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => books.DeleteAsync(seed.Books[0].Id));
        Assert.Equal(ReservationMessages.BookHasReservationHistory, ex.Message);
        Assert.True(await db.Books.AnyAsync(b => b.Id == seed.Books[0].Id));
        Assert.True(await db.Reservations.AnyAsync(r => r.Id == created.Id));
    }

    [Fact]
    public async Task DeleteAsync_WhenAssignedCopyHistoryExists_ThrowsConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var books = scope.ServiceProvider.GetRequiredService<IBookService>();
        var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var created = await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);
        Assert.Equal(seed.Copies[0].Id, created.AssignedBookCopyId);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => books.DeleteAsync(seed.Books[0].Id));
        Assert.Equal(ReservationMessages.BookHasReservationHistory, ex.Message);
        Assert.True(await db.BookCopies.AnyAsync(c => c.Id == seed.Copies[0].Id));
    }

    [Fact]
    public async Task DeleteAsync_WhenNoLoansOrReservations_RemovesBookAndOrphanCounter()
    {
        Guid bookId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var books = scope.ServiceProvider.GetRequiredService<IBookService>();
            var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            bookId = seed.Books[0].Id;
            var created = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, bookId),
                seed.CreatedByUserId);
            await reservations.CancelAsync(
                created.Id,
                new CancelReservationRequest("cleanup"),
                seed.CreatedByUserId);
            db.Reservations.Remove(await db.Reservations.SingleAsync(r => r.Id == created.Id));
            await db.SaveChangesAsync();
            Assert.True(await db.BookReservationCounters.AnyAsync(c => c.BookId == bookId));

            await books.DeleteAsync(bookId);
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        Assert.False(await verifyDb.Books.AnyAsync(b => b.Id == bookId));
        Assert.False(await verifyDb.BookCopies.AnyAsync(c => c.BookId == bookId));
        Assert.False(await verifyDb.BookReservationCounters.AnyAsync(c => c.BookId == bookId));
    }
}
