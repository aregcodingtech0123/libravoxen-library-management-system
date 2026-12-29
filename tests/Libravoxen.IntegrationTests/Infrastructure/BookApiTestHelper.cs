using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Domain.Catalog;

namespace Libravoxen.IntegrationTests.Infrastructure;

public static class BookApiTestHelper
{
    public static Guid DefaultLanguageId => CatalogLanguageIds.Undetermined;

    public static async Task<AuthorDto> CreateAuthorAsync(HttpClient client, string displayName)
    {
        var uniqueName = $"{displayName} {Guid.NewGuid():N}";
        if (uniqueName.Length > 300)
        {
            uniqueName = uniqueName[..300];
        }

        var response = await client.PostAsJsonWithCsrfAsync(
            "/api/authors",
            new CreateAuthorRequest { DisplayName = uniqueName });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthorDto>())!;
    }

    public static async Task<BookDto> CreateBookAsync(
        HttpClient client,
        string title,
        string isbn,
        params Guid[] authorIds)
    {
        var response = await client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = title,
            Isbn = isbn,
            LanguageId = DefaultLanguageId,
            AuthorIds = authorIds.ToList(),
            CategoryIds = []
        });

        if (response.StatusCode != HttpStatusCode.Created)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Create book failed: {(int)response.StatusCode} {body}");
        }

        return (await response.Content.ReadFromJsonAsync<BookDto>())!;
    }

    public static async Task<BookDto> CreateBookWithAuthorNameAsync(
        HttpClient client,
        string title,
        string isbn,
        string authorDisplayName)
    {
        var author = await CreateAuthorAsync(client, authorDisplayName);
        return await CreateBookAsync(client, title, isbn, author.Id);
    }
}