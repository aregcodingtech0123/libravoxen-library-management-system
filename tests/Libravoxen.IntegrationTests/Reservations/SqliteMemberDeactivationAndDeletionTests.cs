using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class SqliteMemberDeactivationAndDeletionTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;

    public SqliteMemberDeactivationAndDeletionTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.CreateClient();
    }

    [Fact]
    public async Task DeactivateAsync_CancelsReadyHold_RotatesToken_PromotesWaiter()
    {
        Guid readyId;
        Guid waiterId;
        Guid copyId;
        byte[] tokenBefore;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            copyId = seed1.Copies[0].Id;
            var ready = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed1.Member.Id, seed1.Books[0].Id),
                seed1.CreatedByUserId);
            var waiter = await reservations.CreateAsync(
                new CreateStaffReservationRequest(seed2.Member.Id, seed1.Books[0].Id),
                seed2.CreatedByUserId);
            readyId = ready.Id;
            waiterId = waiter.Id;
            tokenBefore = (await repository.GetByIdAsync(readyId))!.RowVersion.ToArray();

            var members = scope.ServiceProvider.GetRequiredService<IMemberService>();
            await members.DeactivateAsync(seed1.Member.Id);
        }

        using var verify = _factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var cancelled = await verifyDb.Reservations.SingleAsync(r => r.Id == readyId);
        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Equal(ReservationTransitionValidator.SystemActor, cancelled.CancelledBy);
        Assert.Null(cancelled.CancelledByUserId);
        Assert.Equal("MemberDeactivated", cancelled.CancellationReason);
        Assert.Equal(copyId, cancelled.AssignedBookCopyId);
        Assert.Null(cancelled.BookCopyId);
        Assert.False(tokenBefore.SequenceEqual(cancelled.RowVersion));

        var promoted = await verifyDb.Reservations.SingleAsync(r => r.Id == waiterId);
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted.Status);
        Assert.Equal(copyId, promoted.BookCopyId);
    }

    [Fact]
    public async Task ConcurrentDeactivateAndCreate_LeavesNoActiveReservationForInactiveMember()
    {
        Guid memberId;
        Guid staffId;
        Guid extraBookId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 2);
            memberId = seed.Member.Id;
            staffId = seed.CreatedByUserId;
            extraBookId = seed.Books[1].Id;
            await reservations.CreateAsync(
                new CreateStaffReservationRequest(memberId, seed.Books[0].Id), staffId);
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
        Assert.Equal(
            0,
            await verifyDb.Reservations.CountAsync(r =>
                r.MemberId == memberId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup)));
    }

    [Fact]
    public async Task DeleteAsync_WhenReservationHistoryExists_ThrowsConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var books = scope.ServiceProvider.GetRequiredService<IBookService>();
        var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        await reservations.CreateAsync(
            new CreateStaffReservationRequest(seed.Member.Id, seed.Books[0].Id),
            seed.CreatedByUserId);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => books.DeleteAsync(seed.Books[0].Id));
        Assert.Equal(ReservationMessages.BookHasReservationHistory, ex.Message);
        Assert.True(await db.Books.AnyAsync(b => b.Id == seed.Books[0].Id));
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
        }
    }
}
