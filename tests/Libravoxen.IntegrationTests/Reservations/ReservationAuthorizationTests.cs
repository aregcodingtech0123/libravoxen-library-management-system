using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Infrastructure.Identity;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationAuthorizationTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public ReservationAuthorizationTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task F01_Anonymous_Returns401()
    {
        var client = _factory.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/reservations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/reservations/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/reservations", new CreateStaffReservationRequest(Guid.NewGuid(), Guid.NewGuid()))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsync("/api/reservations/expiry-sweep", null)).StatusCode);
    }

    [Fact]
    public async Task F02_AdminAndLibrarian_AreAllowed()
    {
        var admin = await _factory.CreateAuthenticatedAdminClientAsync();
        var member = await ReservationApiTestHelper.CreateMemberAsync(admin);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(admin);

        var list = await admin.GetAsync("/api/reservations");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        var created = await ReservationApiTestHelper.CreateReservationAsync(admin, member.Id, book.Id);
        var sweep = await admin.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, sweep.StatusCode);

        var librarian = await _factory.CreateAuthenticatedLibrarianClientAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await librarian.GetAsync("/api/reservations")).StatusCode);
        var cancel = await librarian.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{created.Id}/cancel",
            new CancelReservationRequest("Librarian cancel"));
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
    }

    [Fact]
    public async Task F03_AuthenticatedNonStaff_Returns403()
    {
        const string password = "NonStaffPass1!";
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"norole-{suffix}@test.libravoxen.local";

        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = "No Staff Role",
                EmailConfirmed = true,
                IsActive = true
            };
            var created = await users.CreateAsync(user, password);
            Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));
            Assert.Empty(await users.GetRolesAsync(user));
        }

        var client = await _factory.CreateAuthenticatedClientAsync(email, password);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/reservations")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostAsJsonWithCsrfAsync(
                "/api/reservations",
                new CreateStaffReservationRequest(Guid.NewGuid(), Guid.NewGuid()))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep")).StatusCode);
    }

    [Fact]
    public async Task F04_MissingAndInvalidCsrf_Returns400()
    {
        var client = await _factory.CreateAuthenticatedAdminClientAsync();
        var member = await ReservationApiTestHelper.CreateMemberAsync(client);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(client);
        var created = await ReservationApiTestHelper.CreateReservationAsync(client, member.Id, book.Id);

        var missing = await client.PostAsJsonAsync(
            "/api/reservations",
            new CreateStaffReservationRequest(member.Id, book.Id));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        await client.FetchCsrfTokenAsync();
        using (var invalidCreate = new HttpRequestMessage(HttpMethod.Post, "/api/reservations")
        {
            Content = JsonContent.Create(new CreateStaffReservationRequest(member.Id, book.Id))
        })
        {
            invalidCreate.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, "invalid-token");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidCreate)).StatusCode);
        }

        using (var invalidCancel = new HttpRequestMessage(HttpMethod.Post, $"/api/reservations/{created.Id}/cancel")
        {
            Content = JsonContent.Create(new CancelReservationRequest("x"))
        })
        {
            invalidCancel.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, "invalid-token");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidCancel)).StatusCode);
        }

        using (var invalidSweep = new HttpRequestMessage(HttpMethod.Post, "/api/reservations/expiry-sweep"))
        {
            invalidSweep.Headers.TryAddWithoutValidation(HttpClientAuthExtensions.CsrfHeaderName, "invalid-token");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidSweep)).StatusCode);
        }

        var stillReady = await client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{created.Id}");
        Assert.Equal(Domain.Reservations.ReservationStatus.ReadyForPickup, stillReady!.Status);
    }

    [Fact]
    public async Task F05_ClientSuppliedActorFields_AreIgnored()
    {
        var client = await _factory.CreateAuthenticatedAdminClientAsync();
        var staffId = await ReservationApiTestHelper.GetCurrentUserIdAsync(client);
        var spoofed = Guid.NewGuid();
        var member = await ReservationApiTestHelper.CreateMemberAsync(client);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(client);

        var create = await client.PostAsJsonWithCsrfAsync("/api/reservations", new
        {
            memberId = member.Id,
            bookId = book.Id,
            createdByUserId = spoofed,
            cancelledByUserId = spoofed,
            expiredByUserId = spoofed
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(created);
        Assert.Equal(staffId, created.CreatedByUserId);
        Assert.NotEqual(spoofed, created.CreatedByUserId);

        var cancel = await client.PostAsJsonWithCsrfAsync($"/api/reservations/{created.Id}/cancel", new
        {
            cancellationReason = "Patron requested",
            cancelledByUserId = spoofed,
            createdByUserId = spoofed
        });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var cancelled = await cancel.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(cancelled);
        Assert.Equal(staffId, cancelled.CancelledByUserId);
        Assert.NotEqual(spoofed, cancelled.CancelledByUserId);
    }
}

public class ReservationTransientApiTests : IClassFixture<TransientReservationWebApplicationFactory>
{
    private readonly TransientReservationWebApplicationFactory _factory;

    public ReservationTransientApiTests(TransientReservationWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task F06_TransientPersistenceException_Returns503()
    {
        var client = await _factory.CreateAuthenticatedAdminClientAsync();
        var response = await client.PostAsJsonWithCsrfAsync(
            "/api/reservations",
            new CreateStaffReservationRequest(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(503, json.GetProperty("status").GetInt32());
    }
}
