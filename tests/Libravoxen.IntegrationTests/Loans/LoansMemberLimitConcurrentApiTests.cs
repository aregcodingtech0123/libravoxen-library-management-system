using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Loans;

[Collection("Loans Member Limit Concurrent")]
public class LoansMemberLimitConcurrentApiTests : IClassFixture<ConcurrentMemberLimitWebApplicationFactory>
{
    private readonly ConcurrentMemberLimitWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public LoansMemberLimitConcurrentApiTests(ConcurrentMemberLimitWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task ConcurrentCheckout_WhenMemberHasFourActiveLoans_OneCreatedOneConflict()
    {
        var member = await CreateMemberAsync();
        var firstFourCopies = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            firstFourCopies.Add(await CreateCopyAsync($"ML-Seed-{i}"));
        }

        foreach (var copyId in firstFourCopies)
        {
            Assert.Equal(HttpStatusCode.Created, (await CheckoutAsync(member.Id, copyId)).StatusCode);
        }

        Assert.Equal(4, await GetActiveLoanCountAsync(member.Id));

        var copyA = await CreateCopyAsync("ML-Race-A");
        var copyB = await CreateCopyAsync("ML-Race-B");

        _factory.Gate.EnableForTest(coordinatedActiveLoanCount: 4);
        try
        {
            var taskA = CheckoutAsync(member.Id, copyA);
            var taskB = CheckoutAsync(member.Id, copyB);
            var responses = await Task.WhenAll(taskA, taskB);
            var statusCodes = responses.Select(r => r.StatusCode).OrderBy(s => s).ToArray();

            Assert.Equal(2, _factory.Gate.ActiveLoanCountObservations);
            Assert.DoesNotContain(HttpStatusCode.InternalServerError, statusCodes);
            Assert.Equal(HttpStatusCode.Created, statusCodes[0]);
            Assert.Equal(HttpStatusCode.Conflict, statusCodes[1]);
            Assert.Equal(5, await GetActiveLoanCountAsync(member.Id));
        }
        finally
        {
            _factory.Gate.Disable();
        }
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
            MemberNumber = $"MC{Guid.NewGuid():N}"[..12],
            FirstName = "Concurrent",
            LastName = "Limit",
            Email = $"mc-{suffix}@example.com"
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
            Title = $"{title}-{suffix}",
            Isbn = $"978-mc-{suffix}",
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = $"MC-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);
        return copy.Id;
    }
}