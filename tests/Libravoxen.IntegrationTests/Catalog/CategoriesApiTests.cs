using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Catalog;

public class CategoriesApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public CategoriesApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Category_Hierarchy_Move_Deactivate_Work()
    {
        var root = await CreateCategoryAsync("Science", null);
        var child = await CreateCategoryAsync("Physics", root.Id);
        var grandchild = await CreateCategoryAsync("Quantum", child.Id);

        var selfParent = await _client.PatchAsJsonWithCsrfAsync(
            $"/api/categories/{child.Id}/parent",
            new MoveCategoryParentRequest { ParentCategoryId = child.Id });
        Assert.Equal(HttpStatusCode.Conflict, selfParent.StatusCode);

        var cycle = await _client.PatchAsJsonWithCsrfAsync(
            $"/api/categories/{root.Id}/parent",
            new MoveCategoryParentRequest { ParentCategoryId = grandchild.Id });
        Assert.Equal(HttpStatusCode.Conflict, cycle.StatusCode);

        var missingParent = await _client.PatchAsJsonWithCsrfAsync(
            $"/api/categories/{child.Id}/parent",
            new MoveCategoryParentRequest { ParentCategoryId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, missingParent.StatusCode);

        var deactivate = await _client.PatchEmptyWithCsrfAsync($"/api/categories/{child.Id}/deactivate");
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);

        var get = await _client.GetAsync($"/api/categories/{child.Id}");
        var dto = await get.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(dto);
        Assert.False(dto.IsActive);

        var reactivate = await _client.PatchEmptyWithCsrfAsync($"/api/categories/{child.Id}/reactivate");
        Assert.Equal(HttpStatusCode.NoContent, reactivate.StatusCode);
    }

    private async Task<CategoryDto> CreateCategoryAsync(string name, Guid? parentId)
    {
        var response = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest { Name = name, ParentCategoryId = parentId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CategoryDto>())!;
    }
}