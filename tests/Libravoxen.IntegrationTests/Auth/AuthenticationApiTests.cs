using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Users.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Auth;

[Collection("Authentication API")]
public class AuthenticationApiTests
{
    private static async Task<TResult> WithFactoryAsync<TResult>(
        Func<LibravoxenWebApplicationFactory, Task<TResult>> action)
    {
        await using var factory = new LibravoxenWebApplicationFactory();
        return await action(factory);
    }

    [Fact]
    public Task Login_WithValidCredentials_SetsAuthenticatedSession() =>
        WithFactoryAsync(async factory =>
        {
            var client = factory.CreateAnonymousClient();
            await client.LoginAsync(TestAuthCredentials.BootstrapAdminEmail, TestAuthCredentials.BootstrapAdminPassword);

            var me = await client.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
            Assert.NotNull(me);
            Assert.Equal(TestAuthCredentials.BootstrapAdminEmail, me.Email);
            Assert.Contains(RoleNames.Admin, me.Roles);
            return true;
        });

    [Fact]
    public Task Login_WithInvalidCredentials_Returns401() =>
        WithFactoryAsync(async factory =>
        {
            var client = factory.CreateAnonymousClient();
            var csrf = await client.FetchCsrfTokenAsync();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new LoginRequest
                {
                    Email = TestAuthCredentials.BootstrapAdminEmail,
                    Password = TestAuthCredentials.WrongPassword
                })
            };
            request.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, csrf);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
            return true;
        });

    [Fact]
    public Task Login_WhenAccountInactive_Returns401() =>
        WithFactoryAsync(async factory =>
        {
            var admin = await factory.CreateAuthenticatedAdminClientAsync();
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var email = $"inactive-{suffix}@test.libravoxen.local";
            var create = await admin.PostAsJsonWithCsrfAsync("/api/users", new CreateSystemAccountRequest
            {
                DisplayName = "Inactive Librarian",
                Email = email,
                Password = TestAuthCredentials.LibrarianPassword
            });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var created = await create.Content.ReadFromJsonAsync<SystemAccountDto>();
            Assert.NotNull(created);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteWithCsrfAsync($"/api/users/{created.Id}")).StatusCode);

            var client = factory.CreateAnonymousClient();
            var csrf = await client.FetchCsrfTokenAsync();
            using var login = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new LoginRequest { Email = email, Password = TestAuthCredentials.LibrarianPassword })
            };
            login.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, csrf);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(login)).StatusCode);
            return true;
        });

    [Fact]
    public Task Login_RepeatedFailures_TriggersLockout() =>
        WithFactoryAsync(async factory =>
        {
            var client = factory.CreateAnonymousClient();
            for (var i = 0; i < 5; i++)
            {
                var csrf = await client.FetchCsrfTokenAsync();
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
                {
                    Content = JsonContent.Create(new LoginRequest
                    {
                        Email = TestAuthCredentials.BootstrapAdminEmail,
                        Password = TestAuthCredentials.WrongPassword
                    })
                };
                request.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, csrf);
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
            }

            var finalCsrf = await client.FetchCsrfTokenAsync();
            using var finalAttempt = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new LoginRequest
                {
                    Email = TestAuthCredentials.BootstrapAdminEmail,
                    Password = TestAuthCredentials.BootstrapAdminPassword
                })
            };
            finalAttempt.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, finalCsrf);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(finalAttempt)).StatusCode);
            return true;
        });

    [Fact]
    public Task Me_RequiresAuthentication() =>
        WithFactoryAsync(async factory =>
        {
            var client = factory.CreateAnonymousClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            return true;
        });

    [Fact]
    public Task ProtectedLibraryEndpoint_WithoutAuthentication_Returns401() =>
        WithFactoryAsync(async factory =>
        {
            var client = factory.CreateAnonymousClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/books")).StatusCode);
            return true;
        });

    [Fact]
    public Task Logout_ClearsSession() =>
        WithFactoryAsync(async factory =>
        {
            var client = await factory.CreateAuthenticatedAdminClientAsync();
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostEmptyWithCsrfAsync("/api/auth/logout")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            return true;
        });

    [Fact]
    public Task ChangePassword_RequiresCurrentPassword() =>
        WithFactoryAsync(async factory =>
        {
            var client = await factory.CreateAuthenticatedAdminClientAsync();
            var change = await client.PostAsJsonWithCsrfAsync("/api/auth/change-password", new ChangePasswordRequest
            {
                CurrentPassword = TestAuthCredentials.WrongPassword,
                NewPassword = "NewSecurePass1!",
                ConfirmNewPassword = "NewSecurePass1!"
            });
            Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);
            return true;
        });

    [Fact]
    public Task ChangePassword_EnforcesPasswordPolicy() =>
        WithFactoryAsync(async factory =>
        {
            var client = await factory.CreateAuthenticatedAdminClientAsync();
            var change = await client.PostAsJsonWithCsrfAsync("/api/auth/change-password", new ChangePasswordRequest
            {
                CurrentPassword = TestAuthCredentials.BootstrapAdminPassword,
                NewPassword = "short",
                ConfirmNewPassword = "short"
            });
            Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);
            return true;
        });

    [Fact]
    public Task CsrfToken_IsPubliclyAccessible() =>
        WithFactoryAsync(async factory =>
        {
            var client = factory.CreateAnonymousClient();
            var response = await client.GetAsync("/api/auth/csrf-token");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<CsrfTokenResponse>();
            Assert.False(string.IsNullOrWhiteSpace(body?.Token));
            return true;
        });

    [Fact]
    public Task MutatingRequest_WithoutCsrfToken_Returns400() =>
        WithFactoryAsync(async factory =>
        {
            var client = await factory.CreateAuthenticatedAdminClientAsync();
            var response = await client.PostAsJsonAsync("/api/books", new { title = "x", isbn = "1", author = "a" });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return true;
        });

    [Fact]
    public Task MutatingRequest_WithValidCsrf_AllowsOperation() =>
        WithFactoryAsync(async factory =>
        {
            var client = await factory.CreateAuthenticatedAdminClientAsync();
            var response = await client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
            {
                Title = $"Csrf Book {Guid.NewGuid():N}",
                Isbn = $"978-csrf-{Guid.NewGuid():N}"[..17],
                Author = "Author"
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return true;
        });

    [Fact]
    public Task MutatingRequest_WithInvalidCsrf_Returns400() =>
        WithFactoryAsync(async factory =>
        {
            var client = await factory.CreateAuthenticatedAdminClientAsync();
            await client.FetchCsrfTokenAsync();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/books")
            {
                Content = JsonContent.Create(new
                {
                    title = "Bad Csrf",
                    isbn = $"978-bad-{Guid.NewGuid():N}",
                    author = "Author"
                })
            };
            request.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, "invalid-token");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(request)).StatusCode);
            return true;
        });

    [Fact]
    public Task Librarian_CannotAccessUserManagement_Returns403() =>
        WithFactoryAsync(async factory =>
        {
            var admin = await factory.CreateAuthenticatedAdminClientAsync();
            var librarian = await factory.CreateAuthenticatedLibrarianClientAsync(admin);
            Assert.Equal(HttpStatusCode.Forbidden, (await librarian.GetAsync("/api/users")).StatusCode);
            return true;
        });

    [Fact]
    public Task Admin_CanCreateAndListLibrarianAccounts() =>
        WithFactoryAsync(async factory =>
        {
            var admin = await factory.CreateAuthenticatedAdminClientAsync();
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var email = $"managed-{suffix}@test.libravoxen.local";
            var create = await admin.PostAsJsonWithCsrfAsync("/api/users", new CreateSystemAccountRequest
            {
                DisplayName = "Managed Librarian",
                Email = email,
                Password = TestAuthCredentials.LibrarianPassword
            });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);

            var list = await admin.GetFromJsonAsync<PagedResult<SystemAccountDto>>("/api/users?page=1&pageSize=100");
            Assert.NotNull(list);
            Assert.Contains(list.Items, a => a.Email == email && a.Role == RoleNames.Librarian);
            return true;
        });

    [Fact]
    public Task Admin_CanDeactivateLibrarian_PreventingLogin() =>
        WithFactoryAsync(async factory =>
        {
            var admin = await factory.CreateAuthenticatedAdminClientAsync();
            var librarian = await factory.CreateAuthenticatedLibrarianClientAsync(admin);
            var me = await librarian.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
            Assert.NotNull(me);

            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteWithCsrfAsync($"/api/users/{me.Id}")).StatusCode);

            var fresh = factory.CreateAnonymousClient();
            var csrf = await fresh.FetchCsrfTokenAsync();
            using var login = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new LoginRequest
                {
                    Email = me.Email,
                    Password = TestAuthCredentials.LibrarianPassword
                })
            };
            login.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, csrf);
            Assert.Equal(HttpStatusCode.Unauthorized, (await fresh.SendAsync(login)).StatusCode);
            return true;
        });

    [Fact]
    public Task Librarian_CanAccessLibraryEndpoints() =>
        WithFactoryAsync(async factory =>
        {
            var admin = await factory.CreateAuthenticatedAdminClientAsync();
            var librarian = await factory.CreateAuthenticatedLibrarianClientAsync(admin);
            Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync("/api/books")).StatusCode);
            return true;
        });

    [Fact]
    public Task Admin_CanAccessLibraryEndpoints() =>
        WithFactoryAsync(async factory =>
        {
            var admin = await factory.CreateAuthenticatedAdminClientAsync();
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/books")).StatusCode);
            return true;
        });

}