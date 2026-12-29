using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Libravoxen.Application.Books;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Books;

public class BookAtomicitySqliteTests(LibravoxenWebApplicationFactory factory)
    : BookAtomicityAndLegacyIntegrationTests(factory), IClassFixture<LibravoxenWebApplicationFactory>;

public class BookAtomicitySqlServerTests(SqlServerWebApplicationFactory factory)
    : BookAtomicityAndLegacyIntegrationTests(factory), IClassFixture<SqlServerWebApplicationFactory>;

public abstract class BookAtomicityAndLegacyIntegrationTests
{
    private readonly IServiceProvider _services;
    private readonly HttpClient _client;

    protected BookAtomicityAndLegacyIntegrationTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task CreateBook_WhenCategoryMissing_DoesNotPersistBook()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var before = await db.Books.CountAsync();

        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Atomic Author");
        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Orphan Guard",
            Isbn = $"978-orph-{Guid.NewGuid():N}"[..16],
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [author.Id],
            CategoryIds = [Guid.NewGuid()]
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await db.Books.CountAsync());
        Assert.False(await db.Books.AnyAsync(b => b.Title == "Orphan Guard"));
    }

    [Fact]
    public async Task UpdateBook_WhenAuthorMissing_PreservesOriginalRelationships()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Stable Author");
        var categoryResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = $"Stable {Guid.NewGuid():N}" });
        var category = await categoryResponse.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(category);

        var created = await BookApiTestHelper.CreateBookAsync(
            _client,
            "Stable Title",
            $"978-stb-{Guid.NewGuid():N}"[..16],
            author.Id);
        await _client.PutAsJsonWithCsrfAsync($"/api/books/{created.Id}", new UpdateBookRequest
        {
            Title = created.Title,
            Isbn = created.Isbn,
            LanguageId = created.LanguageId,
            AuthorIds = [author.Id],
            CategoryIds = [category.Id]
        });

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{created.Id}", new UpdateBookRequest
        {
            Title = "Mutated Title",
            Isbn = created.Isbn,
            LanguageId = created.LanguageId,
            AuthorIds = [Guid.NewGuid()],
            CategoryIds = [category.Id]
        });
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);

        var fetched = await _client.GetFromJsonAsync<BookDto>($"/api/books/{created.Id}");
        Assert.NotNull(fetched);
        Assert.Equal("Stable Title", fetched.Title);
        Assert.Single(fetched.Authors);
        Assert.Equal(author.Id, fetched.Authors[0].Id);
        Assert.Single(fetched.Categories);
    }

    [Fact]
    public async Task ExecuteInTransaction_WhenFkViolatedAfterBookInsert_RollsBackBook()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var books = scope.ServiceProvider.GetRequiredService<IBookRepository>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<Application.Catalog.Relationships.IBookAuthorRepository>();

        var authorId = Guid.NewGuid();
        db.Authors.Add(new Author
        {
            Id = authorId,
            DisplayName = "Tx Author",
            NormalizedName = $"TX-{authorId:N}"
        });
        await db.SaveChangesAsync();

        var bookId = Guid.NewGuid();
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await books.ExecuteInTransactionAsync(async cancellationToken =>
            {
                await books.AddAsync(
                    new Book
                    {
                        Id = bookId,
                        Title = "Tx Rollback",
                        Isbn = $"978-tx-{Guid.NewGuid():N}"[..16],
                        LanguageId = CatalogLanguageIds.Undetermined
                    },
                    cancellationToken);
                await books.SaveChangesAsync(cancellationToken);
                await bookAuthors.ReplaceAuthorsForBookAsync(bookId, [authorId], cancellationToken);
                await db.BookCategories.AddAsync(
                    new BookCategory { BookId = bookId, CategoryId = Guid.NewGuid() },
                    cancellationToken);
            }, CancellationToken.None);
        });

        Assert.False(await db.Books.AnyAsync(b => b.Id == bookId));
        Assert.False(await db.BookAuthors.AnyAsync(ba => ba.BookId == bookId));
    }

    [Fact]
    public async Task LegacyAuthor_OnMigratedBook_IsPreservedWhenPrimaryAuthorChanges()
    {
        const string legacyScalar = "Alice, Bob";
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var primaryId = Guid.NewGuid();
        var replacementId = Guid.NewGuid();
        db.Authors.AddRange(
            new Author { Id = primaryId, DisplayName = "Alice, Bob", NormalizedName = CatalogNameNormalizer.Normalize(legacyScalar) },
            new Author { Id = replacementId, DisplayName = "Solo Author", NormalizedName = CatalogNameNormalizer.Normalize("Solo Author") });

        var bookId = Guid.NewGuid();
        db.Books.Add(new Book
        {
            Id = bookId,
            Title = "Legacy Preserve",
            Isbn = $"978-leg-{Guid.NewGuid():N}"[..16],
            LanguageId = CatalogLanguageIds.Undetermined,
            LegacyAuthor = legacyScalar,
            RequiresAuthorReview = true
        });
        await db.SaveChangesAsync();
        db.BookAuthors.Add(new BookAuthor { BookId = bookId, AuthorId = primaryId, AuthorOrder = 1 });
        await db.SaveChangesAsync();

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{bookId}", new UpdateBookRequest
        {
            Title = "Legacy Preserve Renamed",
            Isbn = $"978-leg-{Guid.NewGuid():N}"[..16],
            LanguageId = CatalogLanguageIds.Undetermined,
            AuthorIds = [replacementId],
            CategoryIds = []
        });
        update.EnsureSuccessStatusCode();

        var stored = await db.Books.AsNoTracking().SingleAsync(b => b.Id == bookId);
        Assert.Equal(legacyScalar, stored.LegacyAuthor);
        Assert.Equal("Legacy Preserve Renamed", stored.Title);
    }
}