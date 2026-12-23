using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Loans;

public class LoansMemberLimitApiTests : IClassFixture<FixedTimeWebApplicationFactory>
{
    private readonly HttpClient _client;

    public LoansMemberLimitApiTests(FixedTimeWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Checkout_FifthActiveLoanSucceeds_SixthReturnsConflict()
    {
        var member = await CreateMemberAsync();
        var copyIds = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            copyIds.Add(await CreateCopyAsync($"Limit Book {i}"));
        }

        for (var i = 0; i < 5; i++)
        {
            var response = await CheckoutAsync(member.Id, copyIds[i]);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        Assert.Equal(5, await GetActiveLoanCountAsync(member.Id));

        var sixth = await CheckoutAsync(member.Id, copyIds[5]);
        Assert.Equal(HttpStatusCode.Conflict, sixth.StatusCode);
        Assert.Equal(5, await GetActiveLoanCountAsync(member.Id));
    }

    [Fact]
    public async Task Checkout_AfterReturn_FreesSlotForAnotherCheckout()
    {
        var member = await CreateMemberAsync();
        var copies = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            copies.Add(await CreateCopyAsync($"Return Slot {i}"));
        }

        Guid? firstLoanId = null;
        for (var i = 0; i < 5; i++)
        {
            var checkout = await CheckoutAsync(member.Id, copies[i]);
            Assert.Equal(HttpStatusCode.Created, checkout.StatusCode);
            if (i == 0)
            {
                var loan = await checkout.Content.ReadFromJsonAsync<LoanDto>();
                firstLoanId = loan!.Id;
            }
        }

        var blocked = await CheckoutAsync(member.Id, copies[5]);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        Assert.NotNull(firstLoanId);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostEmptyWithCsrfAsync($"/api/loans/{firstLoanId}/return")).StatusCode);
        Assert.Equal(4, await GetActiveLoanCountAsync(member.Id));

        var afterReturn = await CheckoutAsync(member.Id, copies[5]);
        Assert.Equal(HttpStatusCode.Created, afterReturn.StatusCode);
        Assert.Equal(5, await GetActiveLoanCountAsync(member.Id));
    }

    [Fact]
    public async Task Checkout_WhenLimitReached_ReturnsExpectedConflictMessage()
    {
        var member = await CreateMemberAsync();
        var copies = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            copies.Add(await CreateCopyAsync($"Msg Limit {i}"));
        }

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await CheckoutAsync(member.Id, copies[i])).StatusCode);
        }

        var response = await CheckoutAsync(member.Id, copies[5]);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("maximum of 5 active loans", body, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<HttpResponseMessage> CheckoutAsync(Guid memberId, Guid copyId) =>
        await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = copyId
        });

    private async Task<int> GetActiveLoanCountAsync(Guid memberId)
    {
        var page = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?memberId={memberId}&activeOnly=true&pageSize=1");
        Assert.NotNull(page);
        return page.TotalCount;
    }

    private async Task<MemberDto> CreateMemberAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var response = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"LM{Guid.NewGuid():N}"[..12],
            FirstName = "Limit",
            LastName = "Tester",
            Email = $"lm-{suffix}@example.com"
        });
        var member = await response.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);
        return member;
    }

    private async Task<Guid> CreateCopyAsync(string title)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var bookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = $"{title} {suffix}",
            Isbn = $"978-lm-{suffix}",
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = $"LM-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);
        return copy.Id;
    }
}