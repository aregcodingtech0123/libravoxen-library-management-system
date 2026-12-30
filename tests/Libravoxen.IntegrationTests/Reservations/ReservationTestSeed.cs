using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Identity;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.IntegrationTests.Reservations;

internal static class ReservationTestSeed
{
    public static async Task<ReservationSeedContext> SeedAsync(
        LibravoxenDbContext db,
        int bookCount,
        CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(cancellationToken);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"RSV-{suffix}",
            FirstName = "Reserve",
            LastName = "Tester",
            Email = $"reserve-{suffix}@example.com",
            JoinedAtUtc = DateTime.UtcNow,
            IsActive = true
        };
        db.Members.Add(member);

        var books = new List<Book>();
        var copies = new List<BookCopy>();
        for (var i = 0; i < bookCount; i++)
        {
            var book = TestBookEntities.NewBook($"Reserve Title {suffix}-{i}", $"978-{suffix}-{i}");
            books.Add(book);
            db.Books.Add(book);
            var copy = new BookCopy
            {
                Id = Guid.NewGuid(),
                BookId = book.Id,
                Barcode = $"RSV-{suffix}-{i}"
            };
            copies.Add(copy);
            db.BookCopies.Add(copy);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new ReservationSeedContext(member, user.Id, books, copies);
    }

    public readonly record struct ReservationSeedContext(
        Member Member,
        Guid CreatedByUserId,
        IReadOnlyList<Book> Books,
        IReadOnlyList<BookCopy> Copies);
}
