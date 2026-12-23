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
        var createResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "The Hobbit",
            Isbn = "978-0-261-02172-1",
            Author = "J.R.R. Tolkien",
            PublicationYear = 1937
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(created);
        Assert.Equal(0, created.CopyCount);

        var getResponse = await _client.GetAsync($"/api/books/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var updateResponse = await _client.PutAsJsonWithCsrfAsync($"/api/books/{created.Id}", new UpdateBookRequest
        {
            Title = "The Hobbit",
            Isbn = "978-0-261-02172-1",
            Author = "Tolkien",
            PublicationYear = 1937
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
            var filler = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
            {
                Title = title,
                Isbn = $"978-fill-{title}",
                Author = "Author"
            });
            Assert.Equal(HttpStatusCode.Created, filler.StatusCode);
        }

        var multiCopyBookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = $"CopyCount-C-{suffix}",
            Isbn = $"978-multi-{suffix}",
            Author = "Author"
        });
        Assert.Equal(HttpStatusCode.Created, multiCopyBookResponse.StatusCode);
        var multiCopyBook = await multiCopyBookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(multiCopyBook);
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
        var createBookResponse = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Loan History Book",
            Isbn = $"978-hist-{suffix}",
            Author = "Author"
        });
        Assert.Equal(HttpStatusCode.Created, createBookResponse.StatusCode);
        var book = await createBookResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(book);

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
        var request = new CreateBookRequest
        {
            Title = "Book A",
            Isbn = "978-dupe",
            Author = "Author"
        };

        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonWithCsrfAsync("/api/books", request)).StatusCode);
        var second = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = "Book B",
            Isbn = request.Isbn,
            Author = "Author"
        });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }
}