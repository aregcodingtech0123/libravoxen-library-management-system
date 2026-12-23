using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Loans;

[Collection("Loans Checkout")]
public class LoansCheckoutApiTests : IClassFixture<FixedTimeWebApplicationFactory>
{
    private readonly HttpClient _client;

    public LoansCheckoutApiTests(FixedTimeWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Checkout_CreatesLoanWithFixedUtcDueDate()
    {
        var (memberId, copyId, copyBarcode) = await SeedMemberAndCopyAsync();

        var response = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = copyId
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loan = await response.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(loan);
        Assert.True(loan.IsActive);
        Assert.Null(loan.ReturnedAtUtc);
        Assert.Equal(copyBarcode, loan.Barcode);
        Assert.Equal("Checkout Book", loan.BookTitle);

        var expectedCheckout = FixedTimeWebApplicationFactory.FixedCheckoutInstant.UtcDateTime;
        Assert.Equal(expectedCheckout, loan.CheckedOutAtUtc);
        Assert.Equal(expectedCheckout.AddDays(14), loan.DueAtUtc);
    }

    [Fact]
    public async Task Checkout_WhenCopyAlreadyOnLoan_ReturnsConflict()
    {
        var (memberId, copyId, _) = await SeedMemberAndCopyAsync();

        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = copyId
        })).StatusCode);

        var second = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = copyId
        });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Checkout_WhenMemberInactive_ReturnsConflict()
    {
        var (memberId, copyId, _) = await SeedMemberAndCopyAsync();
        var deactivate = await _client.DeleteWithCsrfAsync($"/api/members/{memberId}");
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);

        var response = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = copyId
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Checkout_WhenMemberMissing_ReturnsNotFound()
    {
        var (_, copyId, _) = await SeedMemberAndCopyAsync();

        var response = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = Guid.NewGuid(),
            BookCopyId = copyId
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Checkout_WhenCopyMissing_ReturnsNotFound()
    {
        var (memberId, _, _) = await SeedMemberAndCopyAsync();

        var response = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Checkout_WhenMemberIdEmpty_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new
        {
            memberId = Guid.Empty,
            bookCopyId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Checkout_WhenMemberIdMissing_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new
        {
            bookCopyId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<(Guid MemberId, Guid CopyId, string CopyBarcode)> SeedMemberAndCopyAsync()
    {
        var memberResponse = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"CO-{Guid.NewGuid():N}"[..10],
            FirstName = "Check",
            LastName = "Out",
            Email = $"co-{Guid.NewGuid():N}@example.com"
        });
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        var bookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Checkout Book",
            Isbn = $"978-{Guid.NewGuid():N}"[..13],
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var barcode = $"CO-{Guid.NewGuid():N}"[..12];
        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = barcode
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);

        return (member.Id, copy.Id, barcode);
    }
}