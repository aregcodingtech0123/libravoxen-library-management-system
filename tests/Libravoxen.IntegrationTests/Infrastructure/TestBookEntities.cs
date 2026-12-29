using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.IntegrationTests.Infrastructure;

public static class TestBookEntities
{
    public static Book NewBook(string title, string isbn) =>
        new()
        {
            Id = Guid.NewGuid(),
            Title = title,
            Isbn = isbn,
            Author = title,
            LanguageId = CatalogLanguageIds.Undetermined
        };

    public static async Task<Guid> SeedWithPrimaryAuthorAsync(
        LibravoxenDbContext db,
        string title,
        string isbn,
        string authorDisplayName,
        Guid? bookId = null)
    {
        var normalized = CatalogNameNormalizer.Normalize(authorDisplayName);
        var author = await db.Authors.FirstOrDefaultAsync(a => a.NormalizedName == normalized);
        if (author is null)
        {
            author = new Author
            {
                Id = Guid.NewGuid(),
                DisplayName = authorDisplayName,
                NormalizedName = normalized
            };
            db.Authors.Add(author);
        }

        var id = bookId ?? Guid.NewGuid();
        db.Books.Add(new Book
        {
            Id = id,
            Title = title,
            Isbn = isbn,
            Author = authorDisplayName,
            LanguageId = CatalogLanguageIds.Undetermined,
            LegacyAuthor = authorDisplayName
        });
        await db.SaveChangesAsync();

        db.BookAuthors.Add(new BookAuthor { BookId = id, AuthorId = author.Id, AuthorOrder = 1 });
        await db.SaveChangesAsync();
        return id;
    }
}