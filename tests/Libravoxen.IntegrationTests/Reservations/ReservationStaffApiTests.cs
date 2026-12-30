using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationStaffApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public ReservationStaffApiTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task A01_Create_WhenCopyOnLoan_Returns201Pending()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        await ReservationApiTestHelper.CheckoutAsync(_client, member.Id, copy.Id);

        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);

        Assert.Equal(ReservationStatus.Pending, created.Status);
        Assert.Null(created.BookCopyId);
        Assert.Equal(1, created.QueuePosition);
        var detail = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{created.Id}");
        Assert.NotNull(detail);
        Assert.Equal(created.Id, detail.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/reservations/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task A02_Create_WhenCopyLendable_Returns201ReadyForPickup()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);

        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);

        Assert.Equal(ReservationStatus.ReadyForPickup, created.Status);
        Assert.Equal(copy.Id, created.BookCopyId);
        Assert.Equal(copy.Id, created.AssignedBookCopyId);
        Assert.Null(created.QueuePosition);
    }

    [Fact]
    public async Task A07_FourthActiveReservation_Returns409()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        Guid lastBookId = Guid.Empty;
        for (var i = 0; i < 4; i++)
        {
            var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
            lastBookId = book.Id;
            var response = await ReservationApiTestHelper.PostCreateAsync(_client, member.Id, book.Id);
            if (i < 3)
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                var body = await response.Content.ReadAsStringAsync();
                Assert.Contains(ReservationMessages.MaxActiveReservationsPerMember, body, StringComparison.Ordinal);
            }
        }

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        Assert.Equal(3, await db.Reservations.CountAsync(r => r.MemberId == member.Id));
        Assert.False(await db.BookReservationCounters.AnyAsync(c => c.BookId == lastBookId));
    }

    [Fact]
    public async Task A08_DuplicateActiveMemberAndBook_Returns409()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        await ReservationApiTestHelper.CheckoutAsync(_client, member.Id, copy.Id);
        Assert.Equal(HttpStatusCode.Created, (await ReservationApiTestHelper.PostCreateAsync(_client, member.Id, book.Id)).StatusCode);

        var second = await ReservationApiTestHelper.PostCreateAsync(_client, member.Id, book.Id);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await second.Content.ReadAsStringAsync();
        Assert.Contains(ReservationMessages.DuplicateActiveReservationForTitle, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A09_ZeroCopyBook_Returns409()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var book = await ReservationApiTestHelper.CreateBookWithoutCopiesAsync(_client);

        var response = await ReservationApiTestHelper.PostCreateAsync(_client, member.Id, book.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(ReservationMessages.ZeroCopyBook, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A10_InactiveMember_Returns409()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteWithCsrfAsync($"/api/members/{member.Id}")).StatusCode);

        var response = await ReservationApiTestHelper.PostCreateAsync(_client, member.Id, book.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(ReservationMessages.InactiveMember, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A11_OverdueLoan_AllowsCreate()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        await ReservationApiTestHelper.CheckoutAsync(_client, member.Id, copy.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var loan = await db.Loans.SingleAsync(l => l.BookCopyId == copy.Id && l.ReturnedAtUtc == null);
            loan.DueAtUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }

        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);
        Assert.Equal(ReservationStatus.Pending, created.Status);
    }

    [Fact]
    public async Task A12_UnknownMemberOrBook_Returns404()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ReservationApiTestHelper.PostCreateAsync(_client, Guid.NewGuid(), book.Id)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ReservationApiTestHelper.PostCreateAsync(_client, member.Id, Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task List_InvalidPagination_Returns400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/reservations?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/reservations?pageSize=101")).StatusCode);
    }

    [Fact]
    public async Task B01_ListFiltersAndQueuePosition()
    {
        var holder = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        var ready = await ReservationApiTestHelper.CreateReservationAsync(_client, holder.Id, book.Id);
        Assert.Equal(ReservationStatus.ReadyForPickup, ready.Status);

        var m1 = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var m2 = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var m3 = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var cancelledMember = await ReservationApiTestHelper.CreateMemberAsync(_client);

        var r1 = await ReservationApiTestHelper.CreateReservationAsync(_client, m1.Id, book.Id);
        var r2 = await ReservationApiTestHelper.CreateReservationAsync(_client, m2.Id, book.Id);
        var r3 = await ReservationApiTestHelper.CreateReservationAsync(_client, m3.Id, book.Id);
        var cancelled = await ReservationApiTestHelper.CreateReservationAsync(_client, cancelledMember.Id, book.Id);
        Assert.Equal(
            HttpStatusCode.OK,
            (await _client.PostAsJsonWithCsrfAsync(
                $"/api/reservations/{cancelled.Id}/cancel",
                new CancelReservationRequest("Patron requested"))).StatusCode);

        var pending = await _client.GetFromJsonAsync<PagedResult<ReservationDto>>(
            $"/api/reservations?bookId={book.Id}&status=Pending&page=1&pageSize=20");
        Assert.NotNull(pending);
        var pendingOrdered = pending.Items.OrderBy(i => i.QueueTicket).ToList();
        Assert.Equal(3, pendingOrdered.Count);
        Assert.Equal([1, 2, 3], pendingOrdered.Select(i => i.QueuePosition).ToArray());
        Assert.Equal([r1.Id, r2.Id, r3.Id], pendingOrdered.Select(i => i.Id).ToArray());

        var byMember = await _client.GetFromJsonAsync<PagedResult<ReservationDto>>(
            $"/api/reservations?memberId={m2.Id}");
        Assert.NotNull(byMember);
        Assert.Contains(byMember.Items, i => i.Id == r2.Id);

        var cancelledPage = await _client.GetFromJsonAsync<PagedResult<ReservationDto>>(
            $"/api/reservations?bookId={book.Id}&status=Cancelled");
        Assert.NotNull(cancelledPage);
        Assert.Contains(cancelledPage.Items, i => i.Id == cancelled.Id && i.QueuePosition is null);

        var readyPage = await _client.GetFromJsonAsync<PagedResult<ReservationDto>>(
            $"/api/reservations?bookId={book.Id}&status=ReadyForPickup");
        Assert.NotNull(readyPage);
        Assert.Contains(readyPage.Items, i => i.Id == ready.Id && i.QueuePosition is null);
        Assert.Contains(readyPage.Items, i => i.BookCopyId == copy.Id);
    }

    [Fact]
    public async Task B02_QueuePositionRecalculatesAfterCancel()
    {
        var borrower = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        await ReservationApiTestHelper.CheckoutAsync(_client, borrower.Id, copy.Id);
        var m1 = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var m2 = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var m3 = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var t1 = await ReservationApiTestHelper.CreateReservationAsync(_client, m1.Id, book.Id);
        var t2 = await ReservationApiTestHelper.CreateReservationAsync(_client, m2.Id, book.Id);
        var t3 = await ReservationApiTestHelper.CreateReservationAsync(_client, m3.Id, book.Id);

        var cancel = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{t1.Id}/cancel",
            new CancelReservationRequest("leave queue"));
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        var pending = await _client.GetFromJsonAsync<PagedResult<ReservationDto>>(
            $"/api/reservations?bookId={book.Id}&status=Pending");
        Assert.NotNull(pending);
        var remaining = pending.Items.OrderBy(i => i.QueueTicket).ToList();
        Assert.Equal(2, remaining.Count);
        Assert.Equal(t2.QueueTicket, remaining[0].QueueTicket);
        Assert.Equal(1, remaining[0].QueuePosition);
        Assert.Equal(t3.QueueTicket, remaining[1].QueueTicket);
        Assert.Equal(2, remaining[1].QueuePosition);
    }

    [Fact]
    public async Task C01_CancelPending_Returns200()
    {
        var staffId = await ReservationApiTestHelper.GetCurrentUserIdAsync(_client);
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        await ReservationApiTestHelper.CheckoutAsync(_client, member.Id, copy.Id);
        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);

        var response = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{created.Id}/cancel",
            new CancelReservationRequest("Patron requested"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(cancelled);
        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Equal("Staff", cancelled.CancelledBy);
        Assert.Equal(staffId, cancelled.CancelledByUserId);
        Assert.Equal("Patron requested", cancelled.CancellationReason);
        Assert.Null(cancelled.AssignedBookCopyId);
    }

    [Fact]
    public async Task C02_CancelReadyForPickup_PromotesWaiter()
    {
        var holder = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var waiter = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        var ready = await ReservationApiTestHelper.CreateReservationAsync(_client, holder.Id, book.Id);
        var pending = await ReservationApiTestHelper.CreateReservationAsync(_client, waiter.Id, book.Id);
        Assert.Equal(ReservationStatus.ReadyForPickup, ready.Status);
        Assert.Equal(ReservationStatus.Pending, pending.Status);

        var response = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{ready.Id}/cancel",
            new CancelReservationRequest("Desk cancel"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(cancelled);
        Assert.Null(cancelled.BookCopyId);
        Assert.Equal(copy.Id, cancelled.AssignedBookCopyId);

        var promoted = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{pending.Id}");
        Assert.NotNull(promoted);
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted.Status);
        Assert.Equal(copy.Id, promoted.BookCopyId);
    }

    [Fact]
    public async Task C03_BlankCancellationReason_Returns400()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        await ReservationApiTestHelper.CheckoutAsync(_client, member.Id, copy.Id);
        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);

        var response = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{created.Id}/cancel",
            new CancelReservationRequest("   "));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var stillPending = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{created.Id}");
        Assert.Equal(ReservationStatus.Pending, stillPending!.Status);
    }

    [Fact]
    public async Task C04_RepeatCancel_PreservesOriginalAudit()
    {
        var adminId = await ReservationApiTestHelper.GetCurrentUserIdAsync(_client);
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);

        var firstResponse = await _client.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{created.Id}/cancel",
            new CancelReservationRequest("first"));
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(first);

        var librarian = await _factory.CreateAuthenticatedLibrarianClientAsync(_client);
        var secondResponse = await librarian.PostAsJsonWithCsrfAsync(
            $"/api/reservations/{created.Id}/cancel",
            new CancelReservationRequest("second"));
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(second);
        Assert.Equal(first.CancelledAtUtc, second.CancelledAtUtc);
        Assert.Equal(adminId, second.CancelledByUserId);
        Assert.Equal("first", second.CancellationReason);
        Assert.Equal(ReservationStatus.Cancelled, second.Status);
    }

    [Fact]
    public async Task Mc002_DeleteBookWithReservationHistory_Returns409()
    {
        var member = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, _) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        var created = await ReservationApiTestHelper.CreateReservationAsync(_client, member.Id, book.Id);
        Assert.Equal(
            HttpStatusCode.OK,
            (await _client.PostAsJsonWithCsrfAsync(
                $"/api/reservations/{created.Id}/cancel",
                new CancelReservationRequest("history"))).StatusCode);

        var delete = await _client.DeleteWithCsrfAsync($"/api/books/{book.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        var body = await delete.Content.ReadAsStringAsync();
        Assert.Contains(ReservationMessages.BookHasReservationHistory, body, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/books/{book.Id}")).StatusCode);
    }

    [Fact]
    public async Task Mc003_DeactivateMemberWithHolds_Returns204_CancelsAndPromotes()
    {
        var holder = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var waiter = await ReservationApiTestHelper.CreateMemberAsync(_client);
        var (book, copy) = await ReservationApiTestHelper.CreateBookWithCopyAsync(_client);
        var ready = await ReservationApiTestHelper.CreateReservationAsync(_client, holder.Id, book.Id);
        var pending = await ReservationApiTestHelper.CreateReservationAsync(_client, waiter.Id, book.Id);

        var deactivate = await _client.DeleteWithCsrfAsync($"/api/members/{holder.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);

        var member = await _client.GetFromJsonAsync<MemberDto>($"/api/members/{holder.Id}");
        Assert.False(member!.IsActive);

        var cancelled = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{ready.Id}");
        Assert.NotNull(cancelled);
        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.Equal(ReservationTransitionValidator.SystemActor, cancelled.CancelledBy);
        Assert.Null(cancelled.CancelledByUserId);
        Assert.Equal("MemberDeactivated", cancelled.CancellationReason);
        Assert.Null(cancelled.BookCopyId);
        Assert.Equal(copy.Id, cancelled.AssignedBookCopyId);

        var promoted = await _client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{pending.Id}");
        Assert.Equal(ReservationStatus.ReadyForPickup, promoted!.Status);
        Assert.Equal(copy.Id, promoted.BookCopyId);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteWithCsrfAsync($"/api/members/{holder.Id}")).StatusCode);
    }
}
