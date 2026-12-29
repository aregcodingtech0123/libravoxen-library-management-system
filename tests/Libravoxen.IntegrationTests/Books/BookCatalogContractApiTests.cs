using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.Domain.Catalog;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Books;

public class BookCatalogContractApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public BookCatalogContractApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task CreateBook_MultiAuthor_PreservesOrderAndPrimary()
    {
        var first = await BookApiTestHelper.CreateAuthorAsync(_client, "First Author");
        var second = await BookApiTestHelper.CreateAuthorAsync(_client, "Second Author");

        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Multi Author Title",
            Isbn = $"978-ma-{Guid.NewGuid():N}"[..16],
            LanguageId = CatalogLanguageIds.English,
            AuthorIds = [first.Id, second.Id],
            CategoryIds = []
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(created);
        Assert.Equal(2, created.Authors.Count);
        Assert.Equal([1, 2], created.Authors.Select(a => a.AuthorOrder).ToArray());
        Assert.Equal(first.Id, created.Authors[0].Id);
        Assert.True(created.Authors[0].IsPrimary);
        Assert.Equal(CatalogLanguageIds.English, created.LanguageId);
        Assert.Equal("en", created.Language.IsoCode);
    }

    [Fact]
    public async Task CreateBook_WithPublisherAndCategories_ReturnsEmbeddedSummaries()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Category Author");
        var publisherResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/publishers",
            new CreatePublisherRequest { Name = $"Pub {Guid.NewGuid():N}" });
        publisherResponse.EnsureSuccessStatusCode();
        var publisher = await publisherResponse.Content.ReadFromJsonAsync<PublisherDto>();
        Assert.NotNull(publisher);

        var categoryResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = $"Cat {Guid.NewGuid():N}" });
        categoryResponse.EnsureSuccessStatusCode();
        var category = await categoryResponse.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(category);

        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Full Catalog Book",
            Isbn = $"978-fc-{Guid.NewGuid():N}"[..16],
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            PublisherId = publisher.Id,
            AuthorIds = [author.Id],
            CategoryIds = [category.Id]
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var book = await response.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);
        Assert.NotNull(book.Publisher);
        Assert.Equal(publisher.Id, book.Publisher!.Id);
        Assert.Single(book.Categories);
        Assert.Equal(category.Id, book.Categories[0].Id);
    }

    [Fact]
    public async Task UpdateBook_ReplacesAuthorsAndCategories()
    {
        var originalAuthors = new[]
        {
            await BookApiTestHelper.CreateAuthorAsync(_client, "Original A"),
            await BookApiTestHelper.CreateAuthorAsync(_client, "Original B")
        };
        var replacementAuthor = await BookApiTestHelper.CreateAuthorAsync(_client, "Replacement");

        var originalCategoryResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = $"Orig Cat {Guid.NewGuid():N}" });
        var originalCategory = await originalCategoryResponse.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(originalCategory);

        var newCategoryResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = $"New Cat {Guid.NewGuid():N}" });
        var newCategory = await newCategoryResponse.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(newCategory);

        var createResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Replace Semantics",
            Isbn = $"978-rep-{Guid.NewGuid():N}"[..16],
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [originalAuthors[0].Id, originalAuthors[1].Id],
            CategoryIds = [originalCategory.Id]
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(created);

        var updateResponse = await _client.PutAsJsonWithCsrfAsync($"/api/books/{created.Id}", new UpdateBookRequest
        {
            Title = created.Title,
            Isbn = created.Isbn,
            LanguageId = CatalogLanguageIds.Turkish,
            AuthorIds = [replacementAuthor.Id],
            CategoryIds = [newCategory.Id]
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await updateResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(updated);
        Assert.Equal(CatalogLanguageIds.Turkish, updated.LanguageId);
        Assert.Equal("tr", updated.Language.IsoCode);
        Assert.Single(updated.Authors);
        Assert.Equal(replacementAuthor.Id, updated.Authors[0].Id);
        Assert.Single(updated.Categories);
        Assert.Equal(newCategory.Id, updated.Categories[0].Id);

        var fetched = await _client.GetFromJsonAsync<BookDto>($"/api/books/{created.Id}");
        Assert.NotNull(fetched);
        Assert.Single(fetched.Authors);
        Assert.Equal(replacementAuthor.Id, fetched.Authors[0].Id);
        Assert.DoesNotContain(fetched.Categories, c => c.Id == originalCategory.Id);
    }
}