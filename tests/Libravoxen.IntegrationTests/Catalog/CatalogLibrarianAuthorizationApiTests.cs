using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Catalog;

public class CatalogLibrarianAuthorizationApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    [Fact]
    public async Task Librarian_CanManageCatalogEndpoints_AdminOnlyUsers_RemainsForbidden()
    {
        await using var factory = await LibravoxenWebApplicationFactory.CreateAsync();
        var admin = await factory.CreateAuthenticatedAdminClientAsync();
        var librarian = await factory.CreateAuthenticatedLibrarianClientAsync(admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await librarian.GetAsync("/api/users")).StatusCode);

        var authorCreate = await librarian.PostAsJsonWithCsrfAsync(
            "/api/authors",
            new CreateAuthorRequest { DisplayName = $"Lib Author {Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.Created, authorCreate.StatusCode);
        var author = await authorCreate.Content.ReadFromJsonAsync<AuthorDto>();
        Assert.NotNull(author);

        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync("/api/authors?page=1&pageSize=20")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync($"/api/authors/{author.Id}")).StatusCode);

        var authorUpdate = await librarian.PutAsJsonWithCsrfAsync(
            $"/api/authors/{author.Id}",
            new UpdateAuthorRequest { DisplayName = author.DisplayName + " Updated" });
        Assert.Equal(HttpStatusCode.OK, authorUpdate.StatusCode);

        var publisherCreate = await librarian.PostAsJsonWithCsrfAsync(
            "/api/publishers",
            new CreatePublisherRequest { Name = $"Lib Pub {Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.Created, publisherCreate.StatusCode);
        var publisher = await publisherCreate.Content.ReadFromJsonAsync<PublisherDto>();
        Assert.NotNull(publisher);

        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync("/api/publishers?page=1&pageSize=20")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync($"/api/publishers/{publisher.Id}")).StatusCode);

        var publisherUpdate = await librarian.PutAsJsonWithCsrfAsync(
            $"/api/publishers/{publisher.Id}",
            new UpdatePublisherRequest { Name = publisher.Name + " Updated" });
        Assert.Equal(HttpStatusCode.OK, publisherUpdate.StatusCode);

        var categoryCreate = await librarian.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = $"Lib Cat {Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.Created, categoryCreate.StatusCode);
        var category = await categoryCreate.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(category);

        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync("/api/categories?page=1&pageSize=20")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync($"/api/categories/{category.Id}")).StatusCode);

        var categoryUpdate = await librarian.PutAsJsonWithCsrfAsync(
            $"/api/categories/{category.Id}",
            new UpdateCategoryRequest { Name = category.Name + " Updated", SortOrder = category.SortOrder });
        Assert.Equal(HttpStatusCode.OK, categoryUpdate.StatusCode);

        var childCreate = await librarian.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = $"Lib Child {Guid.NewGuid():N}", ParentCategoryId = category.Id });
        Assert.Equal(HttpStatusCode.Created, childCreate.StatusCode);
        var child = await childCreate.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(child);

        var move = await librarian.PatchAsJsonWithCsrfAsync(
            $"/api/categories/{child.Id}/parent",
            new MoveCategoryParentRequest { ParentCategoryId = null });
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await librarian.PatchEmptyWithCsrfAsync($"/api/categories/{child.Id}/deactivate")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await librarian.PatchEmptyWithCsrfAsync($"/api/categories/{child.Id}/reactivate")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/authors/{author.Id}")).StatusCode);
    }

    [Fact]
    public async Task CatalogEndpoints_Anonymous_Returns401()
    {
        await using var factory = await LibravoxenWebApplicationFactory.CreateAsync();
        var anon = factory.CreateAnonymousClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/authors")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/publishers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/categories")).StatusCode);
    }
}