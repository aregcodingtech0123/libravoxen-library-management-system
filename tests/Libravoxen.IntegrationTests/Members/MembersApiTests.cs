using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Members;

public class MembersApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public MembersApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task MemberEndpoints_CrudDeactivate_AndValidation_Work()
    {
        var create = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = "MEM-100",
            FirstName = "Grace",
            LastName = "Hopper",
            Email = "grace.hopper@example.com"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(created);
        Assert.True(created.IsActive);
        Assert.Equal("grace.hopper@example.com", created.Email);

        var invalidEmail = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = "MEM-101",
            FirstName = "Bad",
            LastName = "Email",
            Email = "invalid"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);

        var duplicateNumber = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = "MEM-100",
            FirstName = "Other",
            LastName = "Person",
            Email = "other@example.com"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateNumber.StatusCode);

        var duplicateEmail = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = "MEM-102",
            FirstName = "Other",
            LastName = "Person",
            Email = "grace.hopper@example.com"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateEmail.StatusCode);

        var list = await _client.GetFromJsonAsync<PagedResult<MemberDto>>("/api/members?page=1&pageSize=100");
        Assert.NotNull(list);
        Assert.Contains(list.Items, m => m.Id == created.Id);

        var update = await _client.PutAsJsonWithCsrfAsync($"/api/members/{created.Id}", new UpdateMemberRequest
        {
            MemberNumber = "MEM-100",
            FirstName = "Grace",
            LastName = "Hopper",
            Email = "grace.b.hopper@example.com"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(updated);
        Assert.Equal("grace.b.hopper@example.com", updated.Email);

        var deactivate = await _client.DeleteWithCsrfAsync($"/api/members/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);

        var afterDeactivate = await _client.GetFromJsonAsync<MemberDto>($"/api/members/{created.Id}");
        Assert.NotNull(afterDeactivate);
        Assert.False(afterDeactivate.IsActive);

        var deactivateAgain = await _client.DeleteWithCsrfAsync($"/api/members/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deactivateAgain.StatusCode);
    }
}