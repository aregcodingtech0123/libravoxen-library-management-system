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

namespace Libravoxen.IntegrationTests.Pagination;

[Collection("Pagination")]
public sealed class PaginationApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly IServiceProvider _services;

    public PaginationApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
        _services = factory.Services;
    }

    [Fact]
    public async Task Books_DefaultPagination_ReturnsPagedShapeAndCopyCount()
    {
        var bookId = await CreateBookAsync("Paged Alpha");

        var page = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books");
        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.True(page.TotalCount >= 1);
        Assert.Contains(page.Items, b => b.Id == bookId && b.CopyCount == 0);
    }

    [Fact]
    public async Task Books_ExplicitPageSize_DistributesAcrossPagesWithoutDuplicates()
    {
        var baseline = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=1&pageSize=1");
        Assert.NotNull(baseline);

        var createdIds = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            createdIds.Add(await CreateBookAsync($"Paged Book {i:D2}"));
        }

        var expectedTotal = baseline.TotalCount + 5;
        var page1 = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=1&pageSize=2");
        var page2 = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=2&pageSize=2");
        Assert.NotNull(page1);
        Assert.NotNull(page2);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Equal(expectedTotal, page1.TotalCount);
        Assert.Equal((int)Math.Ceiling(expectedTotal / 2.0), page1.TotalPages);
        Assert.False(page1.Items.Select(b => b.Id).Intersect(page2.Items.Select(b => b.Id)).Any());
    }

    [Fact]
    public async Task Books_PageBeyondLast_ReturnsEmptyItemsWithMetadata()
    {
        _ = await CreateBookAsync("Lonely Book");

        var page = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=999&pageSize=10");
        Assert.NotNull(page);
        Assert.Empty(page.Items);
        Assert.Equal(999, page.Page);
        Assert.True(page.TotalCount >= 1);
        Assert.True(page.TotalPages >= 1);
    }

    [Theory]
    [InlineData("/api/books?page=0", HttpStatusCode.BadRequest)]
    [InlineData("/api/books?pageSize=0", HttpStatusCode.BadRequest)]
    [InlineData("/api/books?pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("/api/books?page=not-a-number", HttpStatusCode.BadRequest)]
    public async Task Books_InvalidPagination_ReturnsBadRequest(string url, HttpStatusCode expected)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Members_IncludesInactiveMembersInPagedList()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var create = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"PG{Guid.NewGuid():N}"[..12],
            FirstName = "Page",
            LastName = "Member",
            Email = $"pg-{suffix}@example.com"
        });
        var member = await create.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteWithCsrfAsync($"/api/members/{member.Id}")).StatusCode);

        var page = await _client.GetFromJsonAsync<PagedResult<MemberDto>>("/api/members?page=1&pageSize=100");
        Assert.NotNull(page);
        Assert.Contains(page.Items, m => m.Id == member.Id && m.IsActive == false);
    }

    [Fact]
    public async Task Loans_CombinesFiltersWithPagination_UsingFixedOrdering()
    {
        var (memberId, overdueId, currentId) = await SeedLoanPaginationDataAsync();

        var overduePage = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?page=1&pageSize=10&memberId={memberId}&overdueOnly=true");
        Assert.NotNull(overduePage);
        Assert.Single(overduePage.Items);
        Assert.Equal(overdueId, overduePage.Items[0].Id);
        Assert.True(overduePage.Items[0].IsOverdue);
        Assert.DoesNotContain(overduePage.Items, l => l.Id == currentId);

        var activePage = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?page=1&pageSize=1&memberId={memberId}&activeOnly=true");
        Assert.NotNull(activePage);
        Assert.Equal(2, activePage.TotalCount);
        Assert.Single(activePage.Items);
        Assert.Equal(currentId, activePage.Items[0].Id);
        Assert.False(activePage.Items[0].IsOverdue);
    }

    [Fact]
    public async Task Loans_OverdueFilterWithInvalidPagination_StillValidatesPage()
    {
        var response = await _client.GetAsync("/api/loans?overdueOnly=true&page=0");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<Guid> CreateBookAsync(string title)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = title,
            Isbn = $"978-pg-{suffix}",
            Author = "Author"
        });
        response.EnsureSuccessStatusCode();
        var book = await response.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);
        return book.Id;
    }

    private async Task<(Guid MemberId, Guid OverdueLoanId, Guid CurrentLoanId)> SeedLoanPaginationDataAsync()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var memberResponse = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"PL{Guid.NewGuid():N}"[..12],
            FirstName = "Loan",
            LastName = "Pager",
            Email = $"lp-{suffix}@example.com"
        });
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        var overdueCopyId = await CreateCopyForBookAsync("Overdue Copy Book");
        var currentCopyId = await CreateCopyForBookAsync("Current Copy Book");
        var utcNow = DateTime.UtcNow;

        var overdueId = Guid.NewGuid();
        var currentId = Guid.NewGuid();
        db.Loans.AddRange(
            new Loan
            {
                Id = overdueId,
                MemberId = member.Id,
                BookCopyId = overdueCopyId,
                CheckedOutAtUtc = utcNow.AddDays(-20),
                DueAtUtc = utcNow.AddDays(-1)
            },
            new Loan
            {
                Id = currentId,
                MemberId = member.Id,
                BookCopyId = currentCopyId,
                CheckedOutAtUtc = utcNow.AddDays(-1),
                DueAtUtc = utcNow.AddDays(10)
            });
        await db.SaveChangesAsync();

        return (member.Id, overdueId, currentId);
    }

    private async Task<Guid> CreateCopyForBookAsync(string title)
    {
        var bookId = await CreateBookAsync(title);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{bookId}/copies", new CreateBookCopyRequest
        {
            Barcode = $"PG-{suffix}"
        });
        copyResponse.EnsureSuccessStatusCode();
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);
        return copy.Id;
    }
}