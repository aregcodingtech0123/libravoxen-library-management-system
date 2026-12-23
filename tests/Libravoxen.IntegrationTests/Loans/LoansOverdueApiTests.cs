using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Loans;

[Collection("Loans Overdue")]
public class LoansOverdueApiTests : IClassFixture<FixedTimeWebApplicationFactory>
{
    private static DateTime FixedUtcNow => FixedTimeWebApplicationFactory.FixedCheckoutInstant.UtcDateTime;

    private readonly HttpClient _client;
    private readonly IServiceProvider _services;

    public LoansOverdueApiTests(FixedTimeWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
        _services = factory.Services;
    }

    [Fact]
    public async Task GetLoanById_ComputesIsOverdueFromFixedTime()
    {
        var (_, overdueActiveId, currentActiveId, returnedId) = await SeedLoansAsync();

        var overdueDto = await _client.GetFromJsonAsync<LoanDto>($"/api/loans/{overdueActiveId}");
        Assert.NotNull(overdueDto);
        Assert.True(overdueDto.IsOverdue);
        Assert.True(overdueDto.IsActive);

        var currentDto = await _client.GetFromJsonAsync<LoanDto>($"/api/loans/{currentActiveId}");
        Assert.NotNull(currentDto);
        Assert.False(currentDto.IsOverdue);
        Assert.True(currentDto.IsActive);

        var returnedDto = await _client.GetFromJsonAsync<LoanDto>($"/api/loans/{returnedId}");
        Assert.NotNull(returnedDto);
        Assert.False(returnedDto.IsOverdue);
        Assert.False(returnedDto.IsActive);
    }

    [Fact]
    public async Task GetLoans_WhenOverdueOnly_ReturnsOnlyOverdueActiveLoans()
    {
        var (memberId, overdueActiveId, _, _) = await SeedLoansAsync();

        var overdueOnly = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?memberId={memberId}&overdueOnly=true");
        Assert.NotNull(overdueOnly);
        var single = Assert.Single(overdueOnly.Items);
        Assert.Equal(overdueActiveId, single.Id);
        Assert.True(single.IsOverdue);
    }

    [Fact]
    public async Task GetLoans_WhenOverdueOnlyFalse_ReturnsAllLoans()
    {
        var (memberId, _, _, _) = await SeedLoansAsync();

        var all = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?memberId={memberId}&overdueOnly=false");
        Assert.NotNull(all);
        Assert.Equal(3, all.Items.Count);
    }

    [Fact]
    public async Task GetLoans_WhenOverdueOnlyAndActiveOnlyFalse_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/loans?overdueOnly=true&activeOnly=false");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Checkout_ReturnsIsOverdueFalseAtFixedDueDate()
    {
        var member = await CreateMemberAsync();
        var copyId = await CreateBookCopyAsync();

        var checkout = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = member.Id,
            BookCopyId = copyId
        });
        Assert.Equal(HttpStatusCode.Created, checkout.StatusCode);
        var loan = await checkout.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(loan);
        Assert.False(loan.IsOverdue);
        Assert.Equal(FixedUtcNow.AddDays(14), loan.DueAtUtc);
    }

    private async Task<(Guid MemberId, Guid OverdueActiveId, Guid CurrentActiveId, Guid ReturnedId)> SeedLoansAsync()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var member = await CreateMemberAsync();
        var overdueCopyId = await CreateBookCopyAsync();
        var currentCopyId = await CreateBookCopyAsync();
        var returnedCopyId = await CreateBookCopyAsync();

        var overdueActiveId = Guid.NewGuid();
        var currentActiveId = Guid.NewGuid();
        var returnedId = Guid.NewGuid();
        var now = FixedUtcNow;

        db.Loans.AddRange(
            new Loan
            {
                Id = overdueActiveId,
                MemberId = member.Id,
                BookCopyId = overdueCopyId,
                CheckedOutAtUtc = now.AddDays(-20),
                DueAtUtc = now.AddDays(-1)
            },
            new Loan
            {
                Id = currentActiveId,
                MemberId = member.Id,
                BookCopyId = currentCopyId,
                CheckedOutAtUtc = now.AddDays(-2),
                DueAtUtc = now.AddDays(1)
            },
            new Loan
            {
                Id = returnedId,
                MemberId = member.Id,
                BookCopyId = returnedCopyId,
                CheckedOutAtUtc = now.AddDays(-30),
                DueAtUtc = now.AddDays(-10),
                ReturnedAtUtc = now.AddDays(-9)
            });
        await db.SaveChangesAsync();

        return (member.Id, overdueActiveId, currentActiveId, returnedId);
    }

    private async Task<MemberDto> CreateMemberAsync()
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"OD-{Guid.NewGuid():N}"[..12],
            FirstName = "Overdue",
            LastName = "Reader",
            Email = $"od-{Guid.NewGuid():N}@example.com"
        });
        var member = await response.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);
        return member;
    }

    private async Task<Guid> CreateBookCopyAsync()
    {
        var bookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Overdue Seed Book",
            Isbn = $"978-{Guid.NewGuid():N}"[..13],
            Author = "Author"
        });
        var book = await bookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = $"OD-{Guid.NewGuid():N}"[..12]
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);
        return copy.Id;
    }
}