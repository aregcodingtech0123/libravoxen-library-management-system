using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationPersistenceAndLimitTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public ReservationPersistenceAndLimitTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreatePending_PersistsAndCountsActive()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        var created = await repository.CreatePendingReservationAsync(
            seed.Member.Id,
            seed.Books[0].Id,
            seed.CreatedByUserId);

        Assert.Equal(ReservationStatus.Pending, created.Status);
        Assert.Equal(1, created.QueueTicket);
        Assert.Equal(1, await repository.CountActiveReservationsForMemberAsync(seed.Member.Id));
        Assert.True(await repository.HasReservationsForBookAsync(seed.Books[0].Id));
    }

    [Fact]
    public async Task CreatePending_WhenThreeActive_ThrowsConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);

        for (var i = 0; i < 3; i++)
        {
            await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[i].Id, seed.CreatedByUserId);
        }

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[3].Id, seed.CreatedByUserId));
        Assert.Equal(ReservationMessages.MaxActiveReservationsPerMember, ex.Message);
        Assert.Equal(3, await repository.CountActiveReservationsForMemberAsync(seed.Member.Id));
    }

    [Fact]
    public async Task R6_4_PromotionAtLimitDoesNotBlockAndFourthInsertFails()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);

        var first = await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId);
        await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[1].Id, seed.CreatedByUserId);
        await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[2].Id, seed.CreatedByUserId);

        await repository.PromoteToReadyForPickupAsync(first.Id, seed.Copies[0].Id, DateTime.UtcNow);
        Assert.Equal(3, await repository.CountActiveReservationsForMemberAsync(seed.Member.Id));

        await Assert.ThrowsAsync<ConflictException>(() =>
            repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[3].Id, seed.CreatedByUserId));
    }

    [Fact]
    public async Task R6_5_CancelThenCreateSucceeds()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);

        var first = await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId);
        await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[1].Id, seed.CreatedByUserId);
        await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[2].Id, seed.CreatedByUserId);

        await repository.CancelAsync(
            first.Id,
            ReservationTransitionValidator.StaffActor,
            seed.CreatedByUserId,
            "test",
            DateTime.UtcNow);

        var created = await repository.CreatePendingReservationAsync(
            seed.Member.Id,
            seed.Books[3].Id,
            seed.CreatedByUserId);
        Assert.Equal(ReservationStatus.Pending, created.Status);
        Assert.Equal(3, await repository.CountActiveReservationsForMemberAsync(seed.Member.Id));
    }

    [Fact]
    public async Task R6_6_CancelAllActiveClearsCount()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 3);

        for (var i = 0; i < 3; i++)
        {
            await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[i].Id, seed.CreatedByUserId);
        }

        await repository.CancelAllActiveForMemberAsync(seed.Member.Id, DateTime.UtcNow);
        Assert.Equal(0, await repository.CountActiveReservationsForMemberAsync(seed.Member.Id));
    }

    [Fact]
    public async Task AssignedBookCopyId_IsRetainedAfterCancel()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        var created = await repository.CreatePendingReservationAsync(
            seed.Member.Id,
            seed.Books[0].Id,
            seed.CreatedByUserId);
        await repository.PromoteToReadyForPickupAsync(created.Id, seed.Copies[0].Id, DateTime.UtcNow);
        await repository.CancelAsync(
            created.Id,
            ReservationTransitionValidator.StaffActor,
            seed.CreatedByUserId,
            "walk-in",
            DateTime.UtcNow);

        var reloaded = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(reloaded);
        Assert.Null(reloaded.BookCopyId);
        Assert.Equal(seed.Copies[0].Id, reloaded.AssignedBookCopyId);
        Assert.True(await repository.HasReservationsForBookCopyAsync(seed.Copies[0].Id));
    }

    [Fact]
    public async Task Expire_IsIdempotent()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        var created = await repository.CreatePendingReservationAsync(
            seed.Member.Id,
            seed.Books[0].Id,
            seed.CreatedByUserId);
        await repository.PromoteToReadyForPickupAsync(created.Id, seed.Copies[0].Id, DateTime.UtcNow);
        var firstExpire = DateTime.UtcNow.AddMinutes(-1);
        await repository.ExpireAsync(created.Id, seed.CreatedByUserId, firstExpire);
        await repository.ExpireAsync(created.Id, Guid.NewGuid(), DateTime.UtcNow);

        var reloaded = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(firstExpire, reloaded.ExpiredAtUtc);
        Assert.Equal(seed.CreatedByUserId, reloaded.ExpiredByUserId);
    }
}
