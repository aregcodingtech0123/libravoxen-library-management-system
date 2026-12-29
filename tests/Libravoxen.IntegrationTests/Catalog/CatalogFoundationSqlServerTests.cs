using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Catalog;

public class CatalogFoundationSqlServerTests(SqlServerWebApplicationFactory factory) : IClassFixture<SqlServerWebApplicationFactory>
{
    private readonly IServiceProvider _services = factory.Services;

    [Fact]
    public async Task Migrations_Applied_IncludesCatalogFoundation()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains(applied, id => id.Contains("AddCatalogFoundationSqlServer", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BookAuthors_UniqueAuthorOrder_PerBook()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var author2 = new Author { Id = Guid.NewGuid(), DisplayName = "A2", NormalizedName = $"N2-{Guid.NewGuid():N}" };
        var isbn = $"978-mu-{Guid.NewGuid():N}"[..18];
        var bookId = await TestBookEntities.SeedWithPrimaryAuthorAsync(db, "Multi", isbn, "A1");

        db.Authors.Add(author2);
        await db.SaveChangesAsync();

        db.BookAuthors.Add(new BookAuthor { BookId = bookId, AuthorId = author2.Id, AuthorOrder = 1 });
        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesWithConflictTranslationAsync());
    }

    [Fact]
    public async Task Publisher_WithBooks_CannotBeDeleted_ViaEfRemove()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var publisherId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        db.Publishers.Add(new Publisher
        {
            Id = publisherId,
            Name = "Test Pub EF",
            NormalizedName = $"TEST PUB EF {publisherId:N}"
        });
        var book = TestBookEntities.NewBook("T", $"978-pub-{Guid.NewGuid():N}"[..18]);
        book.Id = bookId;
        book.PublisherId = publisherId;
        db.Books.Add(book);
        await db.SaveChangesAsync();

        var trackedPublisher = await db.Publishers
            .Include(p => p.Books)
            .SingleAsync(p => p.Id == publisherId);

        Assert.Single(trackedPublisher.Books);

        db.Publishers.Remove(trackedPublisher);

        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesWithConflictTranslationAsync());

        Assert.True(await db.Publishers.AsNoTracking().AnyAsync(p => p.Id == publisherId));
        Assert.True(await db.Books.AsNoTracking()
            .AnyAsync(b => b.Id == bookId && b.PublisherId == publisherId));
    }

    [Fact]
    public async Task Publisher_WithBooks_CannotBeDeleted_ViaRawSql()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var publisherId = Guid.NewGuid();
        db.Publishers.Add(new Publisher
        {
            Id = publisherId,
            Name = "Test Pub SQL",
            NormalizedName = $"TEST PUB SQL {publisherId:N}"
        });
        var book = TestBookEntities.NewBook("T", $"978-sql-{Guid.NewGuid():N}"[..18]);
        book.PublisherId = publisherId;
        db.Books.Add(book);
        await db.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<Exception>(async () =>
            await db.Database.ExecuteSqlRawAsync("DELETE FROM Publishers WHERE Id = {0}", publisherId));
    }

    [Fact]
    public async Task LegacyStyleAuthorString_Turkish_NormalizedInAuthorTable()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var isbn = $"978-tr-{Guid.NewGuid():N}"[..18];
        var bookId = await TestBookEntities.SeedWithPrimaryAuthorAsync(db, "Türk", isbn, "İlber Ortaylı");

        var normalized = await db.BookAuthors
            .Where(ba => ba.BookId == bookId)
            .Select(ba => ba.Author.NormalizedName)
            .SingleAsync();

        Assert.Equal(CatalogNameNormalizer.Normalize("İlber Ortaylı"), normalized);
    }
}