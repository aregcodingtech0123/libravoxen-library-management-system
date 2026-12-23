using System.Text.Json;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.ApiQuality;

public class OpenApiDocumentationTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public OpenApiDocumentationTests(LibravoxenWebApplicationFactory factory) => _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task SwaggerDocument_IncludesPaginationLoanFiltersAndPagedResultMetadata()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var loansGet = FindPath(root, "/api/Loans", "get");
        AssertLoanListParameters(loansGet);

        var booksGet = FindPath(root, "/api/Books", "get");
        AssertContainsParameter(booksGet, "page");
        AssertContainsParameter(booksGet, "pageSize");

        var booksSchema = root.GetProperty("components").GetProperty("schemas");
        Assert.True(TryFindSchemaContainingProperties(booksSchema, "items", "page", "pageSize", "totalCount", "totalPages"));

        Assert.Contains("traceId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("application/problem+json", json, StringComparison.Ordinal);
    }

    private static JsonElement FindPath(JsonElement root, string path, string method)
    {
        var operation = root.GetProperty("paths").GetProperty(path).GetProperty(method);
        return operation;
    }

    private static void AssertLoanListParameters(JsonElement operation)
    {
        foreach (var name in new[] { "memberId", "bookCopyId", "activeOnly", "overdueOnly", "page", "pageSize" })
            AssertContainsParameter(operation, name);
    }

    private static void AssertContainsParameter(JsonElement operation, string name)
    {
        var parameters = operation.GetProperty("parameters");
        var found = parameters.EnumerateArray().Any(p =>
            p.TryGetProperty("name", out var n) && n.GetString() == name);
        Assert.True(found, $"Expected parameter '{name}' in OpenAPI operation.");
    }

    private static bool TryFindSchemaContainingProperties(JsonElement schemas, params string[] required)
    {
        foreach (var schema in schemas.EnumerateObject())
        {
            if (!schema.Value.TryGetProperty("properties", out var props))
                continue;

            if (required.All(r => props.TryGetProperty(r, out _)))
                return true;
        }

        return false;
    }
}