using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libravoxen.Api.Infrastructure;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.ApiQuality;

public class ProblemDetailsApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public ProblemDetailsApiTests(LibravoxenWebApplicationFactory factory) => _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task GetBook_WhenNotFound_ReturnsProblemDetailsWithTraceId()
    {
        var response = await _client.GetAsync($"/api/books/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var raw = await response.Content.ReadAsStringAsync();
        var problem = JsonSerializer.Deserialize<JsonElement>(raw, JsonOptions);
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
        Assert.Equal("Not Found", problem.GetProperty("title").GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("detail").GetString()));
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        AssertCorrelationHeaderMatchesTraceId(response, problem);
        Assert.DoesNotContain("stackTrace", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateMember_WhenEmailInvalid_ReturnsValidationProblemDetails()
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/members", new
        {
            memberNumber = $"M{Guid.NewGuid():N}"[..10],
            firstName = "Test",
            lastName = "User",
            email = "not-an-email"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.True(problem.TryGetProperty("errors", out _));
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        AssertCorrelationHeaderMatchesTraceId(response, problem);
    }

    [Fact]
    public async Task GetLoans_WhenPaginationInvalid_ReturnsValidationProblemDetailsFromApplication()
    {
        var response = await _client.GetAsync("/api/loans?page=0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.True(problem.TryGetProperty("errors", out _) || problem.TryGetProperty("detail", out _));
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Checkout_WhenCopyAlreadyOnLoan_Returns409ProblemDetails()
    {
        var bookId = await CreateBookAsync();
        var copyId = await AddCopyAsync(bookId);
        var memberId = await CreateMemberAsync();

        var first = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new { memberId, bookCopyId = copyId });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new { memberId, bookCopyId = copyId });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Contains("loan", problem.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
        AssertCorrelationHeaderMatchesTraceId(second, problem);
    }

    private static void AssertCorrelationHeaderMatchesTraceId(HttpResponseMessage response, JsonElement problem)
    {
        Assert.True(response.Headers.TryGetValues(CorrelationId.HeaderName, out var headerValues));
        var header = Assert.Single(headerValues);
        Assert.Equal(header, problem.GetProperty("traceId").GetString());
    }

    private async Task<Guid> CreateBookAsync()
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new
        {
            title = $"M7 {Guid.NewGuid():N}",
            isbn = $"978{Guid.NewGuid():N}"[..13],
            author = "Author",
            publicationYear = 2020
        });
        response.EnsureSuccessStatusCode();
        var book = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        return book.GetProperty("id").GetGuid();
    }

    private async Task<Guid> AddCopyAsync(Guid bookId)
    {
        var response = await _client.PostAsJsonWithCsrfAsync($"/api/books/{bookId}/copies", new { barcode = $"C{Guid.NewGuid():N}"[..12] });
        response.EnsureSuccessStatusCode();
        var copy = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        return copy.GetProperty("id").GetGuid();
    }

    private async Task<Guid> CreateMemberAsync()
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/members", new
        {
            memberNumber = $"M{Guid.NewGuid():N}"[..10],
            firstName = "Member",
            lastName = "One",
            email = $"{Guid.NewGuid():N}@example.com"
        });
        response.EnsureSuccessStatusCode();
        var member = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        return member.GetProperty("id").GetGuid();
    }
}