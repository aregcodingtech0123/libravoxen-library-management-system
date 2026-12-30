using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Reservations;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class SqliteReservationWorkflowTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public SqliteReservationWorkflowTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Create_Cancel_Expiry_AndConflict_WorkOnSqlite()
    {
        var staffId = await ReservationApiTestHelper.GetCurrentUserIdAsync(_client);
        var holder = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var waiter = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);

        var ready = await ReservationApiTestHelper.CreateReservationAsync(_client, holder.Id, book.Id);
        Assert.Equal(ReservationStatus.ReadyForPickup, ready.Status);
        Assert.Equal(copy.Id, ready.BookCopyId);

        var pending = await ReservationApiTestHelper.CreateReservationAsync(_client, waiter.Id, book.Id);
        Assert.Equal(ReservationStatus.Pending, pending.Status);

        var cancel = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{ready.Id}/cancel",
            new CancelReservationRequest("sqlite cancel"));
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var cancelled = await cancel.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(cancelled);
        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Null(cancelled.BookCopyId);
        Assert.Equal(copy.Id, cancelled.AssignedBookCopyId);

        var promoted = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{pending.Id}");
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted!.Status);
        Assert.Equal(copy.Id, promoted.BookCopyId);

        var repeatCancel = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{ready.Id}/cancel",
            new CancelReservationRequest("again"));
        Assert.Equal(HttpStatusCode.OK, repeatCancel.StatusCode);
        var stillCancelled = await repeatCancel.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.Equal(cancelled.CancelledAtUtc, stillCancelled!.CancelledAtUtc);
        Assert.Equal("sqlite cancel", stillCancelled.CancellationReason);

        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            await repository.PromoteToReadyForPickupAsync(
                pending.Id,
                copy.Id,
                DateTime.UtcNow.AddHours(-60));
        }

        var sweep = await _client.PostEmptyWithCsrfAsync("/api/reservations/expiry-sweep");
        Assert.Equal(HttpStatusCode.OK, sweep.StatusCode);
        var sweepDto = await sweep.Content.ReadFromJsonAsync<ExpirySweepResultDto>();
        Assert.NotNull(sweepDto);
        Assert.Equal(1, sweepDto.ExpiredCount);
        Assert.Equal(staffId, (await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{pending.Id}"))!.ExpiredByUserId);

        var zeroCopyBook = await ReservationApiTestHelper.CreateBookWithoutCopiesAsync(_client);
        var zeroCopyMember = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var zeroCopy = await ReservationApiTestHelper.PostCreateAsync(_client, zeroCopyMember.Id, zeroCopyBook.Id);
        Assert.Equal(HttpStatusCode.Conflict, zeroCopy.StatusCode);

        var deleteBook = await _client.DeleteWithCsrfAsync($"/api/books/{book.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteBook.StatusCode);
        var deleteBody = await deleteBook.Content.ReadAsStringAsync();
        Assert.Contains(ReservationMessages.BookHasReservationHistory, deleteBody, StringComparison.Ordinal);
    }
}
