using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Loans;

[Collection("Loans Concurrent Checkout")]
public class LoansConcurrentCheckoutApiTests : IClassFixture<ConcurrentCheckoutWebApplicationFactory>
{
    private readonly ConcurrentCheckoutWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public LoansConcurrentCheckoutApiTests(ConcurrentCheckoutWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task ConcurrentCheckout_TwoMembersSameCopy_OneCreatedOneConflict()
    {
        var (memberAId, memberBId, copyId, returnedLoanId) = await SeedTwoMembersCopyAndReturnedLoanHistoryAsync();

        _factory.Gate.EnableForTest();
        try
        {
            var taskA = _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
            {
                MemberId = memberAId,
                BookCopyId = copyId
            });
            var taskB = _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
            {
                MemberId = memberBId,
                BookCopyId = copyId
            });

            var responses = await Task.WhenAll(taskA, taskB);
            var statusCodes = responses.Select(r => r.StatusCode).OrderBy(s => s).ToArray();

            Assert.Equal(2, _factory.Gate.PreCheckPassesObserved);
            Assert.DoesNotContain(HttpStatusCode.InternalServerError, statusCodes);
            Assert.Equal(HttpStatusCode.Created, statusCodes[0]);
            Assert.Equal(HttpStatusCode.Conflict, statusCodes[1]);

            var activeForCopy = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
                $"/api/loans?bookCopyId={copyId}&activeOnly=true");
            Assert.NotNull(activeForCopy);
            Assert.Single(activeForCopy.Items);

            var allForCopy = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
                $"/api/loans?bookCopyId={copyId}&activeOnly=false");
            Assert.NotNull(allForCopy);
            var historyLoan = Assert.Single(allForCopy.Items, l => l.Id == returnedLoanId);
            Assert.False(historyLoan.IsActive);
            Assert.NotNull(historyLoan.ReturnedAtUtc);
        }
        finally
        {
            _factory.Gate.Disable();
        }
    }

    private async Task<(Guid MemberAId, Guid MemberBId, Guid CopyId, Guid ReturnedLoanId)> SeedTwoMembersCopyAndReturnedLoanHistoryAsync()
    {
        var memberA = await CreateMemberAsync("A");
        var memberB = await CreateMemberAsync("B");
        var (_, copyId, _) = await CreateBookAndCopyAsync();

        var historyCheckout = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberA.Id,
            BookCopyId = copyId
        });
        Assert.Equal(HttpStatusCode.Created, historyCheckout.StatusCode);
        var historyLoan = await historyCheckout.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(historyLoan);

        var returnResponse = await _client.PostEmptyWithCsrfAsync($"/api/loans/{historyLoan.Id}/return");
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);

        return (memberA.Id, memberB.Id, copyId, historyLoan.Id);
    }

    private async Task<MemberDto> CreateMemberAsync(string suffix)
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"CC-{suffix}-{Guid.NewGuid():N}"[..12],
            FirstName = "Concurrent",
            LastName = suffix,
            Email = $"cc-{suffix}-{Guid.NewGuid():N}@example.com"
        });
        var member = await response.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);
        return member;
    }

    private async Task<(Guid BookId, Guid CopyId, string Barcode)> CreateBookAndCopyAsync()
    {
        var bookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Concurrent Checkout Book",
            Isbn = $"978-{Guid.NewGuid():N}"[..13],
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var barcode = $"CC-{Guid.NewGuid():N}"[..12];
        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = barcode
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);

        return (book.Id, copy.Id, barcode);
    }
}