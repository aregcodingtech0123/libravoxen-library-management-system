using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Books;

public class BookPutValidationApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public BookPutValidationApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Put_EmptyCategoryIds_RemovesAllCategories()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Put Cat Author");
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Cat Clear", $"978-pc-{Guid.NewGuid():N}"[..16], author.Id);
        var category = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new Application.Catalog.Categories.Dtos.CreateCategoryRequest { Name = $"C {Guid.NewGuid():N}" });
        var cat = await category.Content.ReadFromJsonAsync<Application.Catalog.Categories.Dtos.CategoryDto>();

        await _client.PutAsJsonWithCsrfAsync($"/api/books/{book.Id}", new UpdateBookRequest
        {
            Title = book.Title,
            Isbn = book.Isbn,
            LanguageId = book.LanguageId,
            AuthorIds = [author.Id],
            CategoryIds = [cat!.Id]
        });

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{book.Id}", new UpdateBookRequest
        {
            Title = book.Title,
            Isbn = book.Isbn,
            LanguageId = book.LanguageId,
            AuthorIds = [author.Id],
            CategoryIds = []
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var dto = await update.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(dto);
        Assert.Empty(dto.Categories);
    }

    [Fact]
    public async Task Put_EmptyAuthorsWithIncompleteFlag_Allowed()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Incomplete Author");
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Incomplete", $"978-inc-{Guid.NewGuid():N}"[..16], author.Id);

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{book.Id}", new UpdateBookRequest
        {
            Title = book.Title,
            Isbn = book.Isbn,
            LanguageId = book.LanguageId,
            AuthorIds = [],
            CategoryIds = [],
            BibliographicIncomplete = true
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var dto = await update.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(dto);
        Assert.True(dto.BibliographicIncomplete);
        Assert.Empty(dto.Authors);
    }

    [Fact]
    public async Task Put_EmptyAuthorsWithoutIncomplete_ReturnsBadRequest()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Need Author");
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Need One", $"978-need-{Guid.NewGuid():N}"[..16], author.Id);

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{book.Id}", new UpdateBookRequest
        {
            Title = book.Title,
            Isbn = book.Isbn,
            LanguageId = book.LanguageId,
            AuthorIds = [],
            CategoryIds = [],
            BibliographicIncomplete = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    [Fact]
    public async Task Put_WithExplicitCollections_UpdatesMetadataWithoutClearingRelationships()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Meta Author");
        var categoryResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new Application.Catalog.Categories.Dtos.CreateCategoryRequest { Name = $"Meta {Guid.NewGuid():N}" });
        var category = await categoryResponse.Content.ReadFromJsonAsync<Application.Catalog.Categories.Dtos.CategoryDto>();
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Before Title", $"978-meta-{Guid.NewGuid():N}"[..16], author.Id);

        await _client.PutAsJsonWithCsrfAsync($"/api/books/{book.Id}", new UpdateBookRequest
        {
            Title = book.Title,
            Isbn = book.Isbn,
            LanguageId = book.LanguageId,
            AuthorIds = [author.Id],
            CategoryIds = [category!.Id]
        });

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{book.Id}", new UpdateBookRequest
        {
            Title = "After Title",
            Isbn = book.Isbn,
            LanguageId = book.LanguageId,
            AuthorIds = [author.Id],
            CategoryIds = [category.Id]
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var dto = await update.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(dto);
        Assert.Equal("After Title", dto.Title);
        Assert.Single(dto.Authors);
        Assert.Equal(author.Id, dto.Authors[0].Id);
        Assert.Single(dto.Categories);
        Assert.Equal(category.Id, dto.Categories[0].Id);
    }

    [Fact]
    public async Task Put_MissingAuthorIds_ReturnsBadRequest()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Bind Author");
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Binding", $"978-bind-{Guid.NewGuid():N}"[..16], author.Id);

        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/books/{book.Id}");
        await request.SetJsonWithCsrfAsync(_client, new
        {
            title = book.Title,
            isbn = book.Isbn,
            languageId = book.LanguageId,
            categoryIds = Array.Empty<Guid>(),
            bibliographicIncomplete = false
        });

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_MissingCategoryIds_ReturnsBadRequest()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Cat Bind");
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Cat Binding", $"978-cb-{Guid.NewGuid():N}"[..16], author.Id);

        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/books/{book.Id}");
        await request.SetJsonWithCsrfAsync(_client, new
        {
            title = book.Title,
            isbn = book.Isbn,
            languageId = book.LanguageId,
            authorIds = new[] { author.Id },
            bibliographicIncomplete = false
        });

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

internal static class HttpRequestMessageExtensions
{
    public static async Task SetJsonWithCsrfAsync(this HttpRequestMessage request, HttpClient client, object body)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        request.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, csrf);
    }
}