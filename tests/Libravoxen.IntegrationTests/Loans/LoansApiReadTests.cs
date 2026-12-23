using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Loans;

public class LoansApiReadTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly IServiceProvider _services;

    public LoansApiReadTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
        _services = factory.Services;
    }

    [Fact]
    public async Task GetLoans_SupportsFilters()
    {
        var (memberId, copyId, activeLoanId, returnedLoanId) = await SeedLoansAsync();

        var all = await _client.GetFromJsonAsync<PagedResult<LoanDto>>($"/api/loans?memberId={memberId}");
        Assert.NotNull(all);
        Assert.Equal(2, all.Items.Count);
        Assert.Equal(2, all.TotalCount);

        var byMember = await _client.GetFromJsonAsync<PagedResult<LoanDto>>($"/api/loans?memberId={memberId}");
        Assert.NotNull(byMember);
        Assert.Equal(2, byMember.Items.Count);

        var byCopy = await _client.GetFromJsonAsync<PagedResult<LoanDto>>($"/api/loans?bookCopyId={copyId}");
        Assert.NotNull(byCopy);
        Assert.Equal(2, byCopy.Items.Count);

        var activeOnly = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?memberId={memberId}&activeOnly=true");
        Assert.NotNull(activeOnly);
        Assert.Single(activeOnly.Items);
        Assert.Equal(activeLoanId, activeOnly.Items[0].Id);
        Assert.True(activeOnly.Items[0].IsActive);

        var getActive = await _client.GetAsync($"/api/loans/{activeLoanId}");
        Assert.Equal(HttpStatusCode.OK, getActive.StatusCode);
        var activeDto = await getActive.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(activeDto);
        Assert.Equal("TEST-BARCODE", activeDto.Barcode);
        Assert.Equal("Seed Book", activeDto.BookTitle);

        var getReturned = await _client.GetFromJsonAsync<LoanDto>($"/api/loans/{returnedLoanId}");
        Assert.NotNull(getReturned);
        Assert.False(getReturned.IsActive);
        Assert.NotNull(getReturned.ReturnedAtUtc);

        var missing = await _client.GetAsync($"/api/loans/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private async Task<(Guid MemberId, Guid CopyId, Guid ActiveLoanId, Guid ReturnedLoanId)> SeedLoansAsync()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var memberResponse = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"M-{Guid.NewGuid():N}".Substring(0, 12),
            FirstName = "Loan",
            LastName = "Reader",
            Email = $"reader-{Guid.NewGuid():N}@example.com"
        });
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        var bookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new Libravoxen.Application.Books.Dtos.CreateBookRequest
        {
            Title = "Seed Book",
            Isbn = $"978-{Guid.NewGuid():N}".Substring(0, 15),
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<Libravoxen.Application.Books.Dtos.BookDto>();
        Assert.NotNull(book);

        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new Libravoxen.Application.Books.Dtos.CreateBookCopyRequest
        {
            Barcode = "TEST-BARCODE"
        });
        var copy = await copyResponse.Content.ReadFromJsonAsync<Libravoxen.Application.Books.Dtos.BookCopyDto>();
        Assert.NotNull(copy);

        var activeLoanId = Guid.NewGuid();
        var returnedLoanId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        db.Loans.AddRange(
            new Loan
            {
                Id = activeLoanId,
                MemberId = member.Id,
                BookCopyId = copy.Id,
                CheckedOutAtUtc = now.AddDays(-2),
                DueAtUtc = now.AddDays(12)
            },
            new Loan
            {
                Id = returnedLoanId,
                MemberId = member.Id,
                BookCopyId = copy.Id,
                CheckedOutAtUtc = now.AddDays(-30),
                DueAtUtc = now.AddDays(-16),
                ReturnedAtUtc = now.AddDays(-15)
            });
        await db.SaveChangesAsync();

        return (member.Id, copy.Id, activeLoanId, returnedLoanId);
    }
}