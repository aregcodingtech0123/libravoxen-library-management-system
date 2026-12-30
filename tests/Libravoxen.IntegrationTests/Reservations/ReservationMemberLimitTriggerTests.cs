using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationMemberLimitTriggerTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly IServiceProvider _services;

    public ReservationMemberLimitTriggerTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
    }

    [Fact]
    public async Task R6_7_DirectFourthActiveInsert_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);
        var now = DateTime.UtcNow;

        for (var i = 0; i < 3; i++)
        {
            db.Reservations.Add(NewPending(seed, i, now, i + 1));
        }

        await db.SaveChangesAsync();

        db.Reservations.Add(NewPending(seed, 3, now, 4));

        await Assert.ThrowsAsync<ConflictException>(() => db.SaveChangesWithConflictTranslationAsync());
    }

    private static Reservation NewPending(ReservationTestSeed.ReservationSeedContext seed, int bookIndex, DateTime now, long ticket) =>
        new()
        {
            Id = Guid.NewGuid(),
            MemberId = seed.Member.Id,
            BookId = seed.Books[bookIndex].Id,
            Status = ReservationStatus.Pending,
            QueueTicket = ticket,
            ReservedAtUtc = now,
            CreatedAtUtc = now,
            CreatedByUserId = seed.CreatedByUserId
        };
}
