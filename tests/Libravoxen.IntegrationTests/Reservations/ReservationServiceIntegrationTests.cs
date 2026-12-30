using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationServiceIntegrationTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public ReservationServiceIntegrationTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateAsync_WhenCopyLendable_PromotesInSameTransaction()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        var dto = await service.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);

        Assert.Equal(ReservationStatus.ReadyForPickup, dto.Status);
        Assert.Equal(seed.Copies[0].Id, dto.BookCopyId);
        Assert.Equal(seed.Copies[0].Id, dto.AssignedBookCopyId);
        Assert.Equal(seed.CreatedByUserId, dto.CreatedByUserId);
        Assert.Equal(dto.ReservedAtUtc, dto.CreatedAtUtc);
        Assert.Equal(dto.ReadyAtUtc!.Value.AddHours(48), dto.PickupDeadlineUtc);
        Assert.Null(dto.QueuePosition);
        Assert.Equal(1, dto.QueueTicket);
    }

    [Fact]
    public async Task CreateAsync_WhenCopyOnLoan_RemainsPending()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = seed.Member.Id,
            BookCopyId = seed.Copies[0].Id,
            CheckedOutAtUtc = DateTime.UtcNow.AddDays(-1),
            DueAtUtc = DateTime.UtcNow.AddDays(13)
        });
        await db.SaveChangesAsync();

        var dto = await service.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);

        Assert.Equal(ReservationStatus.Pending, dto.Status);
        Assert.Null(dto.BookCopyId);
        Assert.Null(dto.AssignedBookCopyId);
        Assert.Equal(1, dto.QueuePosition);
    }

    [Fact]
    public async Task CreateAsync_ZeroCopyBook_ThrowsConflict_WithoutCounter()
    {
        Guid bookId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            var book = TestBookEntities.NewBook($"Zero-{Guid.NewGuid():N}"[..12], $"978-{Guid.NewGuid():N}"[..16]);
            db.Books.Add(book);
            await db.SaveChangesAsync();
            bookId = book.Id;

            var ex = await Assert.ThrowsAsync<ConflictException>(() =>
                service.CreateAsync(
                    new CreateStaffReservationRequest(seed.Member.Id, bookId),
                    seed.CreatedByUserId));
            Assert.Equal(ReservationMessages.ZeroCopyBook, ex.Message);
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        Assert.Equal(0, await verifyDb.Reservations.CountAsync(r => r.BookId == bookId));
        Assert.False(await verifyDb.BookReservationCounters.AnyAsync(c => c.BookId == bookId));
    }

    [Fact]
    public async Task CreateAsync_InactiveMember_ThrowsConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        seed.Member.IsActive = false;
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
                seed.CreatedByUserId));
        Assert.Equal(ReservationMessages.InactiveMember, ex.Message);
        Assert.Equal(0, await db.Reservations.CountAsync(r => r.MemberId == seed.Member.Id));
    }

    [Fact]
    public async Task CreateAsync_FourthActiveReservation_ThrowsConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);

        for (var i = 0; i < 3; i++)
        {
            await service.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, seed.Books[i].Id),
                seed.CreatedByUserId);
        }

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, seed.Books[3].Id),
                seed.CreatedByUserId));
        Assert.Equal(ReservationMessages.MaxActiveReservationsPerMember, ex.Message);
        Assert.Equal(3, await db.Reservations.CountAsync(r => r.MemberId == seed.Member.Id));
        Assert.False(await db.BookReservationCounters.AnyAsync(c => c.BookId == seed.Books[3].Id));
    }

    [Fact]
    public async Task ListAsync_FiltersAndRanksPendingQueueIndependentlyOfTicket()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
        var seed3 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
        var bookId = seed1.Books[0].Id;
        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = seed1.Member.Id,
            BookCopyId = seed1.Copies[0].Id,
            CheckedOutAtUtc = DateTime.UtcNow.AddDays(-1),
            DueAtUtc = DateTime.UtcNow.AddDays(13)
        });
        await db.SaveChangesAsync();

        var r1 = await service.CreateAsync(
            new CreateStaffReservationRequest(seed1.Member.Id, bookId), seed1.CreatedByUserId);
        var r2 = await service.CreateAsync(
            new CreateStaffReservationRequest(seed2.Member.Id, bookId), seed2.CreatedByUserId);
        var r3 = await service.CreateAsync(
            new CreateStaffReservationRequest(seed3.Member.Id, bookId), seed3.CreatedByUserId);

        var page = await service.ListAsync(
            new ReservationListFilter(BookId: bookId, Status: ReservationStatus.Pending), 1, 20);

        Assert.Equal(3, page.TotalCount);
        var byTicket = page.Items.OrderBy(i => i.QueueTicket).ToList();
        Assert.Equal([1, 2, 3], byTicket.Select(i => i.QueuePosition).ToArray());
        Assert.Equal([r1.Id, r2.Id, r3.Id], byTicket.Select(i => i.Id).ToArray());

        await service.CancelAsync(r1.Id, new CancelReservationRequest("leave queue"), seed1.CreatedByUserId);
        var afterCancel = await service.ListAsync(
            new ReservationListFilter(BookId: bookId, Status: ReservationStatus.Pending), 1, 20);
        var remaining = afterCancel.Items.OrderBy(i => i.QueueTicket).ToList();
        Assert.Equal(2, remaining.Count);
        Assert.Equal(r2.QueueTicket, remaining[0].QueueTicket);
        Assert.Equal(1, remaining[0].QueuePosition);
        Assert.Equal(r3.QueueTicket, remaining[1].QueueTicket);
        Assert.Equal(2, remaining[1].QueuePosition);
        Assert.NotEqual(remaining[0].QueueTicket, (long)remaining[0].QueuePosition!);
    }

    [Fact]
    public async Task CancelAsync_Pending_DoesNotPromote()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = seed.Member.Id,
            BookCopyId = seed.Copies[0].Id,
            CheckedOutAtUtc = DateTime.UtcNow.AddDays(-1),
            DueAtUtc = DateTime.UtcNow.AddDays(13)
        });
        await db.SaveChangesAsync();

        var created = await service.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);
        Assert.Equal(ReservationStatus.Pending, created.Status);

        var cancelled = await service.CancelAsync(
            created.Id,
            new CancelReservationRequest("Patron requested"),
            seed.CreatedByUserId);

        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Equal(ReservationTransitionValidator.StaffActor, cancelled.CancelledBy);
        Assert.Equal(seed.CreatedByUserId, cancelled.CancelledByUserId);
        Assert.Equal("Patron requested", cancelled.CancellationReason);
        Assert.Null(cancelled.AssignedBookCopyId);
    }

    [Fact]
    public async Task CancelAsync_ReadyForPickup_ReleasesCopyAndPromotesNext()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
        var bookId = seed1.Books[0].Id;
        var copyId = seed1.Copies[0].Id;

        var r1 = await service.CreateAsync(
            new CreateStaffReservationRequest(seed1.Member.Id, bookId), seed1.CreatedByUserId);
        Assert.Equal(ReservationStatus.ReadyForPickup, r1.Status);

        var r2 = await service.CreateAsync(
            new CreateStaffReservationRequest(seed2.Member.Id, bookId), seed2.CreatedByUserId);
        Assert.Equal(ReservationStatus.Pending, r2.Status);

        var cancelled = await service.CancelAsync(
            r1.Id,
            new CancelReservationRequest("Desk cancel"),
            seed1.CreatedByUserId);

        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Null(cancelled.BookCopyId);
        Assert.Equal(copyId, cancelled.AssignedBookCopyId);

        var promoted = await service.GetByIdAsync(r2.Id);
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted.Status);
        Assert.Equal(copyId, promoted.BookCopyId);
    }

    [Fact]
    public async Task CancelAsync_Repeat_PreservesOriginalAudit()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var created = await service.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);
        var first = await service.CancelAsync(
            created.Id, new CancelReservationRequest("first"), seed.CreatedByUserId);

        var second = await service.CancelAsync(
            created.Id, new CancelReservationRequest("second"), Guid.NewGuid());

        Assert.Equal(first.CancelledAtUtc, second.CancelledAtUtc);
        Assert.Equal(first.CancelledByUserId, second.CancelledByUserId);
        Assert.Equal("first", second.CancellationReason);
        Assert.Equal(ReservationStatus.Cancelled, second.Status);
    }
}

public class ReservationServiceRollbackTests : IClassFixture<FaultingReservationAllocationWebApplicationFactory>
{
    private readonly FaultingReservationAllocationWebApplicationFactory _factory;

    public ReservationServiceRollbackTests(FaultingReservationAllocationWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateAsync_WhenPromotionFails_RollsBackReservationAndCounter()
    {
        Guid bookId;
        Guid memberId;
        _factory.Fault.ThrowOnPromote = true;
        try
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            bookId = seed.Books[0].Id;
            memberId = seed.Member.Id;

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CreateAsync(
                    new CreateStaffReservationRequest(memberId, bookId),
                    seed.CreatedByUserId));
        }
        finally
        {
            _factory.Fault.ThrowOnPromote = false;
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        Assert.Equal(0, await verifyDb.Reservations.CountAsync(r => r.BookId == bookId));
        Assert.False(await verifyDb.BookReservationCounters.AnyAsync(c => c.BookId == bookId));
    }

    [Fact]
    public async Task CancelAsync_WhenPromotionFails_RollsBackReadyHold()
    {
        Guid reservationId;
        Guid copyId;
        Guid staffId;
        using (var setup = _factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var service = setup.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            staffId = seed.CreatedByUserId;
            var created = await service.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
                staffId);
            reservationId = created.Id;
            copyId = created.BookCopyId!.Value;
        }

        _factory.Fault.ThrowOnPromote = true;
        try
        {
            using var scope = _factory.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CancelAsync(
                    reservationId,
                    new CancelReservationRequest("fail"),
                    staffId));
        }
        finally
        {
            _factory.Fault.ThrowOnPromote = false;
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var row = await verifyDb.Reservations.SingleAsync(r => r.Id == reservationId);
        Assert.Equal(ReservationStatus.ReadyForPickup, row.Status);
        Assert.Equal(copyId, row.BookCopyId);
    }

    [Fact]
    public async Task ExpireOverdueAsync_WhenPromotionFails_RollsBackExpiry()
    {
        Guid reservationId;
        Guid staffId;
        using (var setup = _factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var service = setup.ServiceProvider.GetRequiredService<IReservationService>();
            var repository = setup.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            staffId = seed.CreatedByUserId;
            var created = await service.CreateAsync(
                new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
                staffId);
            reservationId = created.Id;
            await repository.PromoteToReadyForPickupAsync(
                reservationId,
                created.BookCopyId!.Value,
                DateTime.UtcNow.AddHours(-60));
        }

        _factory.Fault.ThrowOnPromote = true;
        try
        {
            using var scope = _factory.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExpireOverdueAsync(staffId));
        }
        finally
        {
            _factory.Fault.ThrowOnPromote = false;
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var row = await verifyDb.Reservations.SingleAsync(r => r.Id == reservationId);
        Assert.Equal(ReservationStatus.ReadyForPickup, row.Status);
        Assert.Null(row.ExpiredAtUtc);
    }
}

public class ReservationExpiryIntegrationTests : IClassFixture<ReservationTimeWebApplicationFactory>
{
    private readonly ReservationTimeWebApplicationFactory _factory;

    public ReservationExpiryIntegrationTests(ReservationTimeWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ExpireOverdueAsync_ExactBoundaryAndDelayedSweep()
    {
        Guid readyId;
        Guid waiterId;
        Guid copyId;
        Guid staffId;
        DateTime deadline;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            staffId = seed1.CreatedByUserId;
            copyId = seed1.Copies[0].Id;

            var ready = await service.CreateAsync(
                new CreateStaffReservationRequest(seed1.Member.Id, seed1.Books[0].Id),
                staffId);
            readyId = ready.Id;
            deadline = ready.PickupDeadlineUtc!.Value;

            db.Loans.Add(new Loan
            {
                Id = Guid.NewGuid(),
                MemberId = seed2.Member.Id,
                BookCopyId = copyId,
                CheckedOutAtUtc = _factory.Clock.UtcNow.UtcDateTime,
                DueAtUtc = _factory.Clock.UtcNow.UtcDateTime.AddDays(14)
            });
            await db.SaveChangesAsync();

            var waiter = await service.CreateAsync(
                new CreateStaffReservationRequest(seed2.Member.Id, seed1.Books[0].Id),
                staffId);
            waiterId = waiter.Id;
            Assert.Equal(ReservationStatus.Pending, waiter.Status);

            db.Loans.Remove(db.Loans.Single(l => l.BookCopyId == copyId));
            await db.SaveChangesAsync();
        }

        _factory.Clock.SetUtcNow(new DateTimeOffset(deadline, TimeSpan.Zero));
        using (var atBoundary = _factory.Services.CreateScope())
        {
            var service = atBoundary.ServiceProvider.GetRequiredService<IReservationService>();
            var result = await service.ExpireOverdueAsync(staffId);
            Assert.Equal(0, result.ExpiredCount);
            var stillReady = await service.GetByIdAsync(readyId);
            Assert.Equal(ReservationStatus.ReadyForPickup, stillReady.Status);
        }

        _factory.Clock.SetUtcNow(new DateTimeOffset(deadline.AddSeconds(1), TimeSpan.Zero));
        using (var after = _factory.Services.CreateScope())
        {
            var service = after.ServiceProvider.GetRequiredService<IReservationService>();
            var firstSweep = await service.ExpireOverdueAsync(staffId);
            Assert.Equal(1, firstSweep.ExpiredCount);
            Assert.Equal(1, firstSweep.PromotedCount);

            var expired = await service.GetByIdAsync(readyId);
            Assert.Equal(ReservationStatus.Expired, expired.Status);
            Assert.Equal(staffId, expired.ExpiredByUserId);
            Assert.NotEqual(deadline, expired.ExpiredAtUtc);
            Assert.Null(expired.BookCopyId);
            Assert.Equal(copyId, expired.AssignedBookCopyId);

            var waiter = await service.GetByIdAsync(waiterId);
            Assert.Equal(ReservationStatus.ReadyForPickup, waiter.Status);
            Assert.Equal(copyId, waiter.BookCopyId);

            var secondSweep = await service.ExpireOverdueAsync(staffId);
            Assert.Equal(0, secondSweep.ExpiredCount);
            var stillExpired = await service.GetByIdAsync(readyId);
            Assert.Equal(expired.ExpiredAtUtc, stillExpired.ExpiredAtUtc);
            Assert.Equal(expired.ExpiredByUserId, stillExpired.ExpiredByUserId);
        }
    }
}
