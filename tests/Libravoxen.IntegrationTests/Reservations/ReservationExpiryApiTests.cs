using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Reservations;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Reservations;

[Collection("ReservationExpiryApi")]
public class ReservationExpiryApiTests : IClassFixture<ReservationTimeWebApplicationFactory>
{
    private readonly ReservationTimeWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public ReservationExpiryApiTests(ReservationTimeWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task D01_Through_D04_And_C05_ExpirySweepContracts()
    {
        var staffId = await ReservationApiTestHelper.GetCurrentUserIdAsync(_client);
        var holder = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var waiter = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);

        var ready = await ReservationApiTestHelper.CreateReservationAsync(_client, holder.Id, book.Id);
        Assert.Equal(ReservationStatus.ReadyForPickup, ready.Status);
        var deadline = ready.PickupDeadlineUtc!.Value;

        var pending = await ReservationApiTestHelper.CreateReservationAsync(_client, waiter.Id, book.Id);
        Assert.Equal(ReservationStatus.Pending, pending.Status);

        _factory.Clock.SetUtcNow(new DateTimeOffset(deadline.AddHours(-1), TimeSpan.Zero));
        await ReloginAsync();
        var before = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        var beforeDto = await before.Content.ReadFromJsonAsync<ExpirySweepResultDto>();
        Assert.NotNull(beforeDto);
        Assert.Equal(0, beforeDto.ExpiredCount);
        Assert.Equal(ReservationStatus.ReadyForPickup, (await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{ready.Id}"))!.Status);

        _factory.Clock.SetUtcNow(new DateTimeOffset(deadline, TimeSpan.Zero));
        await ReloginAsync();
        var atBoundary = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, atBoundary.StatusCode);
        Assert.Equal(0, (await atBoundary.Content.ReadFromJsonAsync<ExpirySweepResultDto>())!.ExpiredCount);

        _factory.Clock.SetUtcNow(new DateTimeOffset(deadline.AddSeconds(1), TimeSpan.Zero));
        await ReloginAsync();
        var after = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        var afterDto = await after.Content.ReadFromJsonAsync<ExpirySweepResultDto>();
        Assert.NotNull(afterDto);
        Assert.Equal(1, afterDto.ExpiredCount);
        Assert.Equal(1, afterDto.PromotedCount);

        var expired = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{ready.Id}");
        Assert.NotNull(expired);
        Assert.Equal(ReservationStatus.Expired, expired.Status);
        Assert.Equal(staffId, expired.ExpiredByUserId);
        Assert.NotEqual(deadline, expired.ExpiredAtUtc);
        Assert.Null(expired.BookCopyId);
        Assert.Equal(copy.Id, expired.AssignedBookCopyId);

        var promoted = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{pending.Id}");
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted!.Status);
        Assert.Equal(copy.Id, promoted.BookCopyId);

        var repeat = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        Assert.Equal(0, (await repeat.Content.ReadFromJsonAsync<ExpirySweepResultDto>())!.ExpiredCount);
        var stillExpired = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{ready.Id}");
        Assert.Equal(expired.ExpiredAtUtc, stillExpired!.ExpiredAtUtc);
        Assert.Equal(expired.ExpiredByUserId, stillExpired.ExpiredByUserId);

        var cancelExpired = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{ready.Id}/cancel",
            new CancelReservationRequest("too late"));
        Assert.Equal(HttpStatusCode.Conflict, cancelExpired.StatusCode);
        var conflict = await cancelExpired.Content.ReadAsStringAsync();
        Assert.Contains(ReservationMessages.CannotCancelTerminalReservation, conflict, StringComparison.Ordinal);
    }

    [Fact]
    public async Task D04_MultipleHolds_IdempotentRepeatSweep()
    {
        var staffId = await ReservationApiTestHelper.GetCurrentUserIdAsync(_client);
        var holds = new List<(Guid ReservationId, Guid WaiterId)>();
        for (var i = 0; i < 3; i++)
        {
            var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
            var holder = await ReservationApiTestHelper.CreateMemberAsync(_client);
            var waiter = await ReservationApiTestHelper.CreateMemberAsync(_client);
            var ready = await ReservationApiTestHelper.CreateReservationAsync(_client, holder.Id, book.Id);
            var pending = await ReservationApiTestHelper.CreateReservationAsync(_client, waiter.Id, book.Id);
            Assert.Equal(ReservationStatus.Pending, pending.Status);
            holds.Add((ready.Id, pending.Id));
        }

        _factory.Clock.SetUtcNow(_factory.Clock.UtcNow.AddHours(48).AddSeconds(1));
        await ReloginAsync();

        var first = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstDto = await first.Content.ReadFromJsonAsync<ExpirySweepResultDto>();
        Assert.NotNull(firstDto);
        Assert.True(firstDto.ExpiredCount >= 3, $"Expected at least 3 expiries, got {firstDto.ExpiredCount}.");
        Assert.Equal(3, firstDto.PromotedCount);

        var expired1 = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{holds[0].ReservationId}");
        Assert.Equal(ReservationStatus.Expired, expired1!.Status);
        Assert.Equal(staffId, expired1.ExpiredByUserId);

        var second = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(0, (await second.Content.ReadFromJsonAsync<ExpirySweepResultDto>())!.ExpiredCount);
        var still = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{holds[0].ReservationId}");
        Assert.Equal(expired1.ExpiredAtUtc, still!.ExpiredAtUtc);
        Assert.Equal(expired1.ExpiredByUserId, still.ExpiredByUserId);

        foreach (var hold in holds)
        {
            Assert.Equal(
                ReservationStatus.ReadyForPickup,
                (await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{hold.WaiterId}"))!.Status);
        }
    }

    private Task ReloginAsync() =>
        _client.LoginAsync(TestAuthCredentials.BootstrapAdminEmail, TestAuthCredentials.BootstrapAdminPassword);
}
