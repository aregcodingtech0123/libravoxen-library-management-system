using System.Net.Http.Json;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.Application.Users.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Libravoxen.IntegrationTests.Infrastructure;

public static class HttpClientAuthExtensions
{
    public const string CsrfHeaderName = "X-CSRF-TOKEN";

    public static HttpClient CreateAnonymousClient(this LibravoxenWebApplicationFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false
        });

    public static Task<HttpClient> CreateAuthenticatedAdminClientAsync(this LibravoxenWebApplicationFactory factory) =>
        CreateAuthenticatedClientAsync(factory, TestAuthCredentials.BootstrapAdminEmail, TestAuthCredentials.BootstrapAdminPassword);

    public static Task<HttpClient> CreateAuthenticatedLibrarianClientAsync(
        this LibravoxenWebApplicationFactory factory,
        HttpClient adminClient) =>
        CreateLibrarianAndLoginAsync(factory, adminClient);

    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        this LibravoxenWebApplicationFactory factory,
        string email,
        string password)
    {
        var client = factory.CreateAnonymousClient();
        await client.LoginAsync(email, password);
        return client;
    }

    public static async Task<string> FetchCsrfTokenAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/csrf-token");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        return body!.Token;
    }

    public static async Task LoginAsync(this HttpClient client, string email, string password)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest { Email = email, Password = password })
        };
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    public static async Task<HttpResponseMessage> PostAsJsonWithCsrfAsync<T>(
        this HttpClient client,
        string requestUri,
        T value)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = JsonContent.Create(value)
        };
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PutAsJsonWithCsrfAsync<T>(
        this HttpClient client,
        string requestUri,
        T value)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Put, requestUri)
        {
            Content = JsonContent.Create(value)
        };
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> DeleteWithCsrfAsync(this HttpClient client, string requestUri)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Delete, requestUri);
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PatchAsJsonWithCsrfAsync<T>(
        this HttpClient client,
        string requestUri,
        T value)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, requestUri)
        {
            Content = JsonContent.Create(value)
        };
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PatchEmptyWithCsrfAsync(this HttpClient client, string requestUri)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Patch, requestUri);
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PostEmptyWithCsrfAsync(this HttpClient client, string requestUri)
    {
        var csrf = await client.FetchCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
        request.Headers.TryAddWithoutValidation(CsrfHeaderName, csrf);
        return await client.SendAsync(request);
    }

    private static async Task<HttpClient> CreateLibrarianAndLoginAsync(
        LibravoxenWebApplicationFactory factory,
        HttpClient adminClient)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"librarian-{suffix}@test.libravoxen.local";
        var createResponse = await adminClient.PostAsJsonWithCsrfAsync("/api/users", new CreateSystemAccountRequest
        {
            DisplayName = $"Librarian {suffix}",
            Email = email,
            Password = TestAuthCredentials.LibrarianPassword
        });
        createResponse.EnsureSuccessStatusCode();

        return await factory.CreateAuthenticatedClientAsync(email, TestAuthCredentials.LibrarianPassword);
    }
}