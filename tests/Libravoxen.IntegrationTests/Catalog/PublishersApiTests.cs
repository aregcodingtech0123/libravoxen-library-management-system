using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Catalog;

public class PublishersApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public PublishersApiTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task PublisherEndpoints_Crud_AndDuplicate_Work()
    {
        var create = await _client.PostAsJsonWithCsrfAsync(
            "/api/publishers",
            new CreatePublisherRequest { Name = "Yapı Kredi Yayınları" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<PublisherDto>();
        Assert.NotNull(created);

        var dup = await _client.PostAsJsonWithCsrfAsync(
            "/api/publishers",
            new CreatePublisherRequest { Name = "yapı kredi yayınları" });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Publisher_Delete_WhenReferenced_ReturnsConflict_ViaApi()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var publisherId = Guid.NewGuid();
        db.Publishers.Add(new Publisher
        {
            Id = publisherId,
            Name = "Ref Pub",
            NormalizedName = $"REF PUB {publisherId:N}"
        });
        var pubBook = TestBookEntities.NewBook("T", $"978-pubapi-{Guid.NewGuid():N}"[..18]);
        pubBook.PublisherId = publisherId;
        db.Books.Add(pubBook);
        await db.SaveChangesAsync();

        var delete = await _client.DeleteWithCsrfAsync($"/api/publishers/{publisherId}");
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.True(await db.Publishers.AnyAsync(p => p.Id == publisherId));
    }
}