using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Catalog;

public class CatalogFoundationSqliteTests(LibravoxenWebApplicationFactory factory) : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly IServiceProvider _services = factory.Services;

    [Fact]
    public async Task Migrations_Applied_IncludesCatalogFoundation()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains(applied, id => id.Contains("AddCatalogFoundationSqlite", StringComparison.Ordinal));

        await using var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var list = connection.CreateCommand();
        list.CommandText = "PRAGMA foreign_key_list('Books');";
        await using var reader = await list.ExecuteReaderAsync();
        var hasPublisherFk = false;
        while (await reader.ReadAsync())
        {
            if (reader.GetString(2) == "Publishers" && reader.GetString(3) == "PublisherId")
            {
                hasPublisherFk = true;
            }
        }

        Assert.True(hasPublisherFk, "Books.PublisherId foreign key missing after catalog migration.");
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

        db.Publishers.Remove(trackedPublisher);

        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());

        Assert.True(await db.Publishers.AsNoTracking().AnyAsync(p => p.Id == publisherId));
        Assert.True(await db.Books.AsNoTracking()
            .AnyAsync(b => b.Id == bookId && b.PublisherId == publisherId));
    }

    [Fact]
    public async Task Sqlite_ForeignKeys_AndSeed_AfterMigrations()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        await using var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys;";
            Assert.Equal(1L, Convert.ToInt64(await pragma.ExecuteScalarAsync()));
        }

        await using (var check = connection.CreateCommand())
        {
            check.CommandText = "PRAGMA foreign_key_check;";
            await using var reader = await check.ExecuteReaderAsync();
            Assert.False(await reader.ReadAsync(), "foreign_key_check reported violations.");
        }

        var und = await db.Languages.AsNoTracking().SingleAsync(l => l.IsoCode == "und");
        Assert.Equal(CatalogLanguageIds.Undetermined, und.Id);
        Assert.Equal(3, await db.Languages.CountAsync());
    }

}