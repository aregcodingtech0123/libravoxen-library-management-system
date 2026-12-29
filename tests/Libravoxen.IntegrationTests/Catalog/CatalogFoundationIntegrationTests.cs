using System.Data;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Catalog;

public class CatalogFoundationIntegrationTests(LibravoxenWebApplicationFactory factory) : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly IServiceProvider _services = factory.Services;

    [Fact]
    public async Task Migrations_Applied_IncludesCatalogFoundation()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains(applied, id => id.Contains("AddCatalogFoundationSqlServer", StringComparison.Ordinal));

        await using var connection = (SqlConnection)db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(1)
            FROM sys.foreign_keys fk
            WHERE fk.parent_object_id = OBJECT_ID(N'dbo.Books')
              AND fk.referenced_object_id = OBJECT_ID(N'dbo.Publishers');
            """;
        var fkCount = (int)(await command.ExecuteScalarAsync() ?? 0);
        Assert.True(fkCount >= 1, "Books.PublisherId foreign key missing after catalog migration.");
    }

    [Fact]
    public async Task Languages_Seeded_IncludingUndetermined()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var und = await db.Languages.SingleAsync(l => l.Id == CatalogLanguageIds.Undetermined);
        Assert.Equal("und", und.IsoCode);
        Assert.Equal(3, await db.Languages.CountAsync());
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
    public async Task Book_Create_SyncsPrimaryBookAuthor_AndPreservesScalarAuthor()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var isbn = $"978-cat-{Guid.NewGuid():N}"[..18];
        var bookId = await TestBookEntities.SeedWithPrimaryAuthorAsync(db, "Catalog Test", isbn, "Orhan Pamuk");

        var link = await db.BookAuthors
            .Include(ba => ba.Author)
            .SingleAsync(ba => ba.BookId == bookId);

        Assert.Equal(1, link.AuthorOrder);
        Assert.Equal("Orhan Pamuk", link.Author.DisplayName);
        var persisted = await db.Books.AsNoTracking().SingleAsync(b => b.Id == bookId);
        Assert.Equal("Orhan Pamuk", persisted.LegacyAuthor);
        Assert.Equal(CatalogLanguageIds.Undetermined, persisted.LanguageId);
    }

    [Fact]
    public async Task Book_CommaAuthor_SetsRequiresAuthorReview_WithoutSplitting()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var legacy = "Alice, Bob";
        var book = TestBookEntities.NewBook("Comma Author", $"978-com-{Guid.NewGuid():N}"[..18]);
        book.LegacyAuthor = legacy;
        book.RequiresAuthorReview = CatalogNameNormalizer.RequiresAuthorReview(legacy);
        db.Books.Add(book);
        db.Authors.Add(new Author
        {
            Id = Guid.NewGuid(),
            DisplayName = legacy,
            NormalizedName = CatalogNameNormalizer.Normalize(legacy)
        });
        await db.SaveChangesAsync();

        var authorId = await db.Authors
            .Where(a => a.NormalizedName == CatalogNameNormalizer.Normalize(legacy))
            .Select(a => a.Id)
            .SingleAsync();
        db.BookAuthors.Add(new BookAuthor { BookId = book.Id, AuthorId = authorId, AuthorOrder = 1 });
        await db.SaveChangesAsync();

        var stored = await db.Books.AsNoTracking().SingleAsync(b => b.Id == book.Id);
        Assert.True(stored.RequiresAuthorReview);
        Assert.Equal(legacy, stored.LegacyAuthor);

        var authorCount = await db.BookAuthors.CountAsync(ba => ba.BookId == book.Id);
        Assert.Equal(1, authorCount);
        var display = await db.BookAuthors
            .Where(ba => ba.BookId == book.Id)
            .Select(ba => ba.Author.DisplayName)
            .SingleAsync();
        Assert.Equal(legacy, display);
    }

    [Fact]
    public async Task Book_MayHaveZeroCategories()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var book = TestBookEntities.NewBook("No Categories", $"978-nc-{Guid.NewGuid():N}"[..18]);
        db.Books.Add(book);
        await db.SaveChangesAsync();
        Assert.False(await db.BookCategories.AnyAsync(bc => bc.BookId == book.Id));
    }

    [Fact]
    public async Task Category_Deactivate_PreservesBookCategory()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var category = new Category { Id = Guid.NewGuid(), Name = "Science", IsActive = true };
        var book = TestBookEntities.NewBook("Physics", $"978-phy-{Guid.NewGuid():N}"[..18]);

        db.Categories.Add(category);
        db.Books.Add(book);
        await db.SaveChangesAsync();

        db.BookCategories.Add(new BookCategory { BookId = book.Id, CategoryId = category.Id });
        await db.SaveChangesAsync();

        category.IsActive = false;
        await db.SaveChangesAsync();

        Assert.True(await db.BookCategories.AnyAsync(bc => bc.BookId == book.Id && bc.CategoryId == category.Id));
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

    [Fact]
    public async Task LanguageSeed_MatchesExpectedIds_AfterMigrations()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var und = await db.Languages.AsNoTracking().SingleAsync(l => l.IsoCode == "und");
        Assert.Equal(CatalogLanguageIds.Undetermined, und.Id);
        Assert.Equal(3, await db.Languages.CountAsync());
    }
}