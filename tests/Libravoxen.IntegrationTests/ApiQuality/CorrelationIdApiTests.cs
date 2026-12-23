using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libravoxen.Api.Infrastructure;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.ApiQuality;

public class CorrelationIdApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public CorrelationIdApiTests(LibravoxenWebApplicationFactory factory) => _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task Response_WhenHeaderMissing_GeneratesCorrelationId()
    {
        var response = await _client.GetAsync("/api/health");
        Assert.True(response.Headers.TryGetValues(CorrelationId.HeaderName, out var values));
        var id = Assert.Single(values);
        Assert.Matches("^[a-f0-9]{32}$", id);
    }

    [Fact]
    public async Task Response_WhenValidHeader_PreservesCorrelationId()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Add(CorrelationId.HeaderName, "client-corr-id-01");
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("client-corr-id-01", response.Headers.GetValues(CorrelationId.HeaderName).Single());
    }

    [Fact]
    public async Task Response_WhenInvalidHeader_ReplacesWithGeneratedId()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Add(CorrelationId.HeaderName, "invalid id!");
        var response = await _client.SendAsync(request);
        var id = response.Headers.GetValues(CorrelationId.HeaderName).Single();
        Assert.NotEqual("invalid id!", id);
        Assert.Matches("^[a-f0-9]{32}$", id);
    }

    [Fact]
    public async Task ErrorResponse_IncludesCorrelationHeaderAndMatchingTraceId()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/books/{Guid.NewGuid()}");
        request.Headers.Add(CorrelationId.HeaderName, "err-corr-99");
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("err-corr-99", response.Headers.GetValues(CorrelationId.HeaderName).Single());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal("err-corr-99", problem.GetProperty("traceId").GetString());
    }
}