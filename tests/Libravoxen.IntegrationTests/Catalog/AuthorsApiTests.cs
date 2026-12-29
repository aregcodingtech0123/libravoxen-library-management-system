using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Catalog;

public class AuthorsApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public AuthorsApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task AuthorEndpoints_Crud_AndValidation_Work()
    {
        var create = await _client.PostAsJsonWithCsrfAsync("/api/authors", new CreateAuthorRequest { DisplayName = "Orhan Pamuk" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<AuthorDto>();
        Assert.NotNull(created);

        var dup = await _client.PostAsJsonWithCsrfAsync("/api/authors", new CreateAuthorRequest { DisplayName = "  orhan   pamuk " });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var list = await _client.GetAsync("/api/authors?page=1&pageSize=20");
        var page = await list.Content.ReadFromJsonAsync<PagedResult<AuthorDto>>();
        Assert.NotNull(page);
        Assert.Contains(page.Items, a => a.Id == created.Id);

        var update = await _client.PutAsJsonWithCsrfAsync(
            $"/api/authors/{created.Id}",
            new UpdateAuthorRequest { DisplayName = "Orhan Pamuk (Updated)" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var missing = await _client.GetAsync($"/api/authors/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var bad = await _client.PostAsJsonWithCsrfAsync("/api/authors", new CreateAuthorRequest { DisplayName = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Authors_Anonymous_Returns401()
    {
        await using var factory = await LibravoxenWebApplicationFactory.CreateAsync();
        var anon = factory.CreateAnonymousClient();
        var response = await anon.GetAsync("/api/authors");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}