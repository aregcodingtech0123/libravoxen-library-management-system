using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Loans;

[Collection("Loans Checkout")]
public class LoansReturnApiTests : IClassFixture<FixedTimeWebApplicationFactory>
{
    private readonly HttpClient _client;

    public LoansReturnApiTests(FixedTimeWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Return_ActiveLoan_SetsReturnedAtUtcAndIsInactive()
    {
        var loanId = await CheckoutLoanAsync();

        var response = await _client.PostAsync($"/api/loans/{loanId}/return", content: null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(dto);
        Assert.False(dto.IsActive);
        Assert.NotNull(dto.ReturnedAtUtc);
        Assert.Equal(FixedTimeWebApplicationFactory.FixedCheckoutInstant.UtcDateTime, dto.ReturnedAtUtc);
    }

    [Fact]
    public async Task Return_WhenLoanMissing_ReturnsNotFound()
    {
        var response = await _client.PostAsync($"/api/loans/{Guid.NewGuid()}/return", content: null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Return_WhenCalledTwice_SecondResponsePreservesOriginalReturnedAtUtc()
    {
        var loanId = await CheckoutLoanAsync();

        var first = await _client.PostAsync($"/api/loans/{loanId}/return", content: null);
        var firstDto = await first.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(firstDto);
        Assert.NotNull(firstDto.ReturnedAtUtc);

        var second = await _client.PostAsync($"/api/loans/{loanId}/return", content: null);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondDto = await second.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(secondDto);
        Assert.Equal(firstDto.ReturnedAtUtc, secondDto.ReturnedAtUtc);
        Assert.False(secondDto.IsActive);
    }

    [Fact]
    public async Task Return_ThenCheckoutSameCopy_Succeeds()
    {
        var (loanId, copyId, memberId) = await CheckoutLoanWithIdsAsync();

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/loans/{loanId}/return", content: null)).StatusCode);

        var secondCheckout = await _client.PostAsJsonAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = memberId,
            BookCopyId = copyId
        });
        Assert.Equal(HttpStatusCode.Created, secondCheckout.StatusCode);
    }

    private async Task<Guid> CheckoutLoanAsync()
    {
        var (loanId, _, _) = await CheckoutLoanWithIdsAsync();
        return loanId;
    }

    private async Task<(Guid LoanId, Guid CopyId, Guid MemberId)> CheckoutLoanWithIdsAsync()
    {
        var memberResponse = await _client.PostAsJsonAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"RT-{Guid.NewGuid():N}"[..10],
            FirstName = "Return",
            LastName = "Test",
            Email = $"rt-{Guid.NewGuid():N}@example.com"
        });
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        var bookResponse = await _client.PostAsJsonAsync("/api/books", new CreateBookRequest
        {
            Title = "Return Book",
            Isbn = $"978-{Guid.NewGuid():N}"[..13],
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var barcode = $"RT-{Guid.NewGuid():N}"[..12];
        var copyResponse = await _client.PostAsJsonAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = barcode
        });
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);

        var checkout = await _client.PostAsJsonAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = member.Id,
            BookCopyId = copy.Id
        });
        Assert.Equal(HttpStatusCode.Created, checkout.StatusCode);
        var loan = await checkout.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(loan);

        return (loan.Id, copy.Id, member.Id);
    }
}