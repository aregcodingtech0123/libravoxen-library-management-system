using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Auth;

[Collection("Authentication API")]
public class SessionRevocationApiTests
{
    [Fact]
    public async Task DeactivatedLibrarian_ExistingSessionRevoked_ActiveAdminUnaffected()
    {
        await using var factory = await LibravoxenWebApplicationFactory.CreateAsync();

        var adminClient = await factory.CreateAuthenticatedAdminClientAsync();
        var librarianClient = await factory.CreateAuthenticatedLibrarianClientAsync(adminClient);

        Assert.Equal(HttpStatusCode.OK, (await librarianClient.GetAsync("/api/books")).StatusCode);

        var librarianProfile = await librarianClient.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.NotNull(librarianProfile);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await adminClient.DeleteWithCsrfAsync($"/api/users/{librarianProfile.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await librarianClient.GetAsync("/api/books")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await librarianClient.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await librarianClient.GetAsync("/api/loans")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await librarianClient.GetAsync("/api/auth/me")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/books")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/users")).StatusCode);

        var freshClient = factory.CreateAnonymousClient();
        var csrf = await freshClient.FetchCsrfTokenAsync();
        using var loginAttempt = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest
            {
                Email = librarianProfile.Email,
                Password = TestAuthCredentials.LibrarianPassword
            })
        };
        loginAttempt.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, csrf);
        Assert.Equal(HttpStatusCode.Unauthorized, (await freshClient.SendAsync(loginAttempt)).StatusCode);
    }
}