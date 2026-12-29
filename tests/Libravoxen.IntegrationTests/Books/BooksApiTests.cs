using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Books;

public class BooksApiTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly HttpClient _client;

    public BooksApiTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task BookCrud_AndCopies_WorkEndToEnd()
    {
        var tolkien = await BookApiTestHelper.CreateAuthorAsync(_client, "J.R.R. Tolkien");
        var createResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "The Hobbit",
            Isbn = "978-0-261-02172-1",
            PublicationYear = 1937,
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [tolkien.Id],
            CategoryIds = []
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(created);
        Assert.Equal(0, created.CopyCount);
        Assert.Single(created.Authors);
        Assert.Equal(tolkien.Id, created.Authors[0].Id);

        var getResponse = await _client.GetAsync($"/api/books/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var revisedAuthor = await BookApiTestHelper.CreateAuthorAsync(_client, "Tolkien");
        var updateResponse = await _client.PutAsJsonWithCsrfAsync($"/api/books/{created.Id}", new UpdateBookRequest
        {
            Title = "The Hobbit",
            Isbn = "978-0-261-02172-1",
            PublicationYear = 1937,
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [revisedAuthor.Id],
            CategoryIds = []
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{created.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = "HB-001"
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);

        var duplicateBarcode = await _client.PostAsJsonWithCsrfAsync($"/api/books/{created.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = "HB-001"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateBarcode.StatusCode);

        var copiesResponse = await _client.GetAsync($"/api/books/{created.Id}/copies");
        var copies = await copiesResponse.Content.ReadFromJsonAsync<List<BookCopyDto>>();
        Assert.NotNull(copies);
        Assert.Single(copies);
        Assert.Equal("HB-001", copies[0].Barcode);

        var list = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=1&pageSize=100");
        Assert.NotNull(list);
        Assert.Contains(list.Items, b => b.Id == created.Id && b.CopyCount == 1);

        var deleteResponse = await _client.DeleteWithCsrfAsync($"/api/books/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var missing = await _client.GetAsync($"/api/books/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task ListBooks_Paginated_ReturnsTotalCopyCountNotLimitedByPage()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];

        foreach (var title in new[] { $"CopyCount-A-{suffix}", $"CopyCount-B-{suffix}" })
        {
            await BookApiTestHelper.CreateBookWithAuthorNameAsync(
                _client,
                title,
                $"978-fill-{title}",
                "Author");
        }

        var multiCopyBook = await BookApiTestHelper.CreateBookWithAuthorNameAsync(
            _client,
            $"CopyCount-C-{suffix}",
            $"978-multi-{suffix}",
            "Author");
        Assert.Equal(0, multiCopyBook.CopyCount);

        for (var i = 0; i < 3; i++)
        {
            var copyResponse = await _client.PostAsJsonWithCsrfAsync(
                $"/api/books/{multiCopyBook.Id}/copies",
                new CreateBookCopyRequest { Barcode = $"CC-{suffix}-{i}" });
            Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        }

        var page1 = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Items.Count);
        Assert.All(page1.Items, b => Assert.Equal(0, b.CopyCount));

        var page2 = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?page=2&pageSize=2");
        Assert.NotNull(page2);
        var onSecondPage = Assert.Single(page2.Items, b => b.Id == multiCopyBook.Id);
        Assert.Equal(3, onSecondPage.CopyCount);
    }

    [Fact]
    public async Task DeleteBook_WhenLoanHistoryExists_ReturnsConflictAndPreservesData()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var book = await BookApiTestHelper.CreateBookWithAuthorNameAsync(
            _client,
            "Loan History Book",
            $"978-hist-{suffix}",
            "Author");

        var copyResponse = await _client.PostAsJsonWithCsrfAsync($"/api/books/{book.Id}/copies", new CreateBookCopyRequest
        {
            Barcode = $"HIST-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await copyResponse.Content.ReadFromJsonAsync<BookCopyDto>();
        Assert.NotNull(copy);

        var memberResponse = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"HM{Guid.NewGuid():N}"[..12],
            FirstName = "History",
            LastName = "Borrower",
            Email = $"hist-{suffix}@example.com"
        });
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberDto>();
        Assert.NotNull(member);

        var checkoutResponse = await _client.PostAsJsonWithCsrfAsync("/api/loans/checkout", new CheckoutRequest
        {
            MemberId = member.Id,
            BookCopyId = copy.Id
        });
        Assert.Equal(HttpStatusCode.Created, checkoutResponse.StatusCode);
        var loan = await checkoutResponse.Content.ReadFromJsonAsync<LoanDto>();
        Assert.NotNull(loan);

        var deleteResponse = await _client.DeleteWithCsrfAsync($"/api/books/{book.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/books/{book.Id}")).StatusCode);
        var copies = await _client.GetFromJsonAsync<List<BookCopyDto>>($"/api/books/{book.Id}/copies");
        Assert.NotNull(copies);
        Assert.Contains(copies, c => c.Id == copy.Id && c.Barcode == copy.Barcode);

        var loansForCopy = await _client.GetFromJsonAsync<PagedResult<LoanDto>>(
            $"/api/loans?bookCopyId={copy.Id}");
        Assert.NotNull(loansForCopy);
        Assert.Contains(loansForCopy.Items, l => l.Id == loan.Id && l.IsActive);
    }

    [Fact]
    public async Task CreateBook_WithDuplicateIsbn_ReturnsConflict()
    {
        var isbn = "978-dupe";
        await BookApiTestHelper.CreateBookWithAuthorNameAsync(_client, "Book A", isbn, "Author");

        var second = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Book B",
            Isbn = isbn,
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [(await BookApiTestHelper.CreateAuthorAsync(_client, "Author B")).Id],
            CategoryIds = []
        });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }
}