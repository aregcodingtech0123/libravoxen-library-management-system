using System.Net;
using System.Net.Http.Json;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Domain.Catalog;
using Libravoxen.IntegrationTests.Infrastructure;

namespace Libravoxen.IntegrationTests.Books;

public class BookSearchSqliteTests(LibravoxenWebApplicationFactory factory)
    : BookSearchIntegrationTests(factory), IClassFixture<LibravoxenWebApplicationFactory>;

public class BookSearchAuthSqliteTests(LibravoxenWebApplicationFactory factory)
    : IClassFixture<LibravoxenWebApplicationFactory>
{
    [Fact]
    public async Task Search_Anonymous_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/books?search=test");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

public class BookSearchSqlServerTests(SqlServerWebApplicationFactory factory)
    : BookSearchIntegrationTests(factory), IClassFixture<SqlServerWebApplicationFactory>;

public abstract class BookSearchIntegrationTests
{
    private readonly HttpClient _client;

    protected BookSearchIntegrationTests(LibravoxenWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedAdminClientAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Search_MatchesTitleAndIsbn_CaseInsensitive()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Search Author");
        await BookApiTestHelper.CreateBookAsync(_client, "Unique Hobbit Tale", "978-SRCH-001", author.Id);
        await BookApiTestHelper.CreateBookAsync(_client, "Other", "978-OTHER-999", author.Id);

        var byTitle = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?search=hobbit");
        Assert.NotNull(byTitle);
        Assert.Single(byTitle.Items);
        Assert.Equal("Unique Hobbit Tale", byTitle.Items[0].Title);

        var byIsbn = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?search=srch-001");
        Assert.NotNull(byIsbn);
        Assert.Single(byIsbn.Items);
    }

    [Fact]
    public async Task Search_WhitespaceOnly_ReturnsUnfilteredPage()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Ws Author");
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Whitespace Book", "978-ws-1", author.Id);

        var result = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?search=%20%20");
        Assert.NotNull(result);
        Assert.Contains(result.Items, b => b.Id == book.Id);
    }

    [Fact]
    public async Task Filter_AuthorAndPublisher_CombinesWithAnd()
    {
        var authorA = await BookApiTestHelper.CreateAuthorAsync(_client, "Facet A");
        var authorB = await BookApiTestHelper.CreateAuthorAsync(_client, "Facet B");
        var pubResponse = await _client.PostAsJsonWithCsrfAsync(
            "/api/publishers",
            new CreatePublisherRequest { Name = $"Pub {Guid.NewGuid():N}" });
        var publisher = (await pubResponse.Content.ReadFromJsonAsync<PublisherDto>())!;

        var match = await CreateBookWithPublisherAsync("Pub Match", "978-pm-1", authorA.Id, publisher.Id);
        await CreateBookWithPublisherAsync("Pub Other Author", "978-pm-2", authorB.Id, publisher.Id);
        await BookApiTestHelper.CreateBookAsync(_client, "No Pub", "978-pm-3", authorA.Id);

        var url = $"/api/books?authorId={authorA.Id}&publisherId={publisher.Id}";
        var result = await _client.GetFromJsonAsync<PagedResult<BookDto>>(url);
        Assert.NotNull(result);
        Assert.Single(result.Items);
        Assert.Equal(match.Id, result.Items[0].Id);
    }

    [Fact]
    public async Task Filter_PublicationYear_RangeAndValidation()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Year Author");
        await CreateBookYearAsync("Y2010", "978-y-2010", author.Id, 2010);
        await CreateBookYearAsync("Y2020", "978-y-2020", author.Id, 2020);

        var exact = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?publicationYear=2020");
        Assert.NotNull(exact);
        Assert.Single(exact.Items);
        Assert.Equal(2020, exact.Items[0].PublicationYear);

        var range = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            "/api/books?publicationYearFrom=2015&publicationYearTo=2025");
        Assert.NotNull(range);
        Assert.Single(range.Items);

        var bad = await _client.GetAsync("/api/books?publicationYear=2020&publicationYearFrom=2010");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Filter_Language_ReturnsMatchingBooks()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Lang Author");
        var turkish = await CreateBookLanguageAsync("Turkish Book", "978-tr-1", author.Id, CatalogLanguageIds.Turkish);
        await CreateBookLanguageAsync("English Book", "978-en-1", author.Id, CatalogLanguageIds.English);

        var result = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?languageId={CatalogLanguageIds.Turkish}");
        Assert.NotNull(result);
        Assert.Contains(result.Items, b => b.Id == turkish.Id);
        Assert.DoesNotContain(result.Items, b => b.Language.IsoCode == "en");
    }

    [Fact]
    public async Task Filter_Category_IncludesDescendantsByDefault()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Cat Author");
        var root = await CreateCategoryAsync("Root Facet");
        var child = await CreateCategoryAsync("Child Facet", root.Id);

        var onRoot = await BookApiTestHelper.CreateBookAsync(_client, "On Root", "978-cr-1", author.Id);
        var onChild = await BookApiTestHelper.CreateBookAsync(_client, "On Child", "978-cc-1", author.Id);
        await AssignCategoryAsync(onRoot.Id, root.Id);
        await AssignCategoryAsync(onChild.Id, child.Id);

        var subtree = await _client.GetFromJsonAsync<PagedResult<BookDto>>($"/api/books?categoryId={root.Id}");
        Assert.NotNull(subtree);
        Assert.Equal(2, subtree.Items.Count);
        Assert.Contains(subtree.Items, b => b.Id == onRoot.Id);
        Assert.Contains(subtree.Items, b => b.Id == onChild.Id);

        var exact = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?categoryId={root.Id}&exactCategory=true");
        Assert.NotNull(exact);
        Assert.Single(exact.Items);
        Assert.Equal(onRoot.Id, exact.Items[0].Id);
    }

    [Fact]
    public async Task Filter_Category_IncludesActiveGrandchildThroughInactiveChild()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Inactive Chain");
        var root = await CreateCategoryAsync("Chain A");
        var inactiveChild = await CreateCategoryAsync("Chain B", root.Id);
        var activeGrandchild = await CreateCategoryAsync("Chain C", inactiveChild.Id);

        var deactivate = await _client.PatchEmptyWithCsrfAsync(
            $"/api/categories/{inactiveChild.Id}/deactivate");
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);

        var onGrandchild = await BookApiTestHelper.CreateBookAsync(
            _client,
            "Deep Assignment",
            $"978-deep-{Guid.NewGuid():N}"[..16],
            author.Id);
        await AssignCategoryAsync(onGrandchild.Id, activeGrandchild.Id);

        var subtree = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?categoryId={root.Id}&authorId={author.Id}");
        Assert.NotNull(subtree);
        Assert.Contains(subtree.Items, b => b.Id == onGrandchild.Id);
    }

    [Fact]
    public async Task Filter_Category_InactiveSelected_IncludesDirectAssignmentsAndActiveDescendants()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Inactive Root");
        var inactiveRoot = await CreateCategoryAsync("Inactive Root Cat");
        var child = await CreateCategoryAsync("Active Under Inactive", inactiveRoot.Id);

        await _client.PatchEmptyWithCsrfAsync($"/api/categories/{inactiveRoot.Id}/deactivate");

        var onInactive = await BookApiTestHelper.CreateBookAsync(
            _client,
            "On Inactive Root",
            $"978-inr-{Guid.NewGuid():N}"[..16],
            author.Id);
        await AssignCategoryAsync(onInactive.Id, inactiveRoot.Id);

        var onChild = await BookApiTestHelper.CreateBookAsync(
            _client,
            "On Active Child",
            $"978-iac-{Guid.NewGuid():N}"[..16],
            author.Id);
        await AssignCategoryAsync(onChild.Id, child.Id);

        var filtered = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?categoryId={inactiveRoot.Id}&authorId={author.Id}");
        Assert.NotNull(filtered);
        Assert.Contains(filtered.Items, b => b.Id == onInactive.Id);
        Assert.Contains(filtered.Items, b => b.Id == onChild.Id);

        var exact = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?categoryId={inactiveRoot.Id}&exactCategory=true&authorId={author.Id}");
        Assert.NotNull(exact);
        Assert.Single(exact.Items);
        Assert.Equal(onInactive.Id, exact.Items[0].Id);
    }

    [Fact]
    public async Task Search_TurkishTitle_MatchesDespiteCaseAndDottedLetters()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "TR Title Author");
        const string title = "İstanbul Şehir Rehberi";
        var book = await BookApiTestHelper.CreateBookAsync(
            _client,
            title,
            $"978-trtitle-{Guid.NewGuid():N}"[..18],
            author.Id);

        var lowerDotted = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?search={Uri.EscapeDataString("istanbul")}&authorId={author.Id}");
        Assert.NotNull(lowerDotted);
        Assert.Contains(lowerDotted.Items, b => b.Id == book.Id);

        var upperI = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?search={Uri.EscapeDataString("İSTANBUL")}&authorId={author.Id}");
        Assert.NotNull(upperI);
        Assert.Contains(upperI.Items, b => b.Id == book.Id);

        var sehirAscii = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?search={Uri.EscapeDataString("şehir")}&authorId={author.Id}");
        Assert.NotNull(sehirAscii);
        Assert.Contains(sehirAscii.Items, b => b.Id == book.Id);
    }

    [Fact]
    public async Task Search_Isbn_RemainsExactWithPunctuation()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Isbn Case");
        const string isbn = "978-TR-ISBN-77";
        var book = await BookApiTestHelper.CreateBookAsync(_client, "Isbn Holder", isbn, author.Id);

        var match = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?search={Uri.EscapeDataString("TR-ISBN")}");
        Assert.NotNull(match);
        Assert.Contains(match.Items, b => b.Id == book.Id);
    }

    [Fact]
    public async Task Filter_Category_UnknownId_Returns404()
    {
        var response = await _client.GetAsync($"/api/books?categoryId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Filter_Availability_ReflectsActiveLoans()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Avail Author");
        var availableBook = await BookApiTestHelper.CreateBookAsync(_client, "Avail One", "978-av-1", author.Id);
        var borrowedBook = await BookApiTestHelper.CreateBookAsync(_client, "Borrowed One", "978-av-2", author.Id);
        var noCopyBook = await BookApiTestHelper.CreateBookAsync(_client, "No Copies", "978-av-3", author.Id);

        await AddCopyAsync(availableBook.Id, "AV-OK");
        var copyBorrowed = await AddCopyAsync(borrowedBook.Id, "AV-BR");
        await CheckoutCopyAsync(copyBorrowed);

        var availableOnly = await _client.GetFromJsonAsync<PagedResult<BookDto>>("/api/books?availability=available");
        Assert.NotNull(availableOnly);
        Assert.Contains(availableOnly.Items, b => b.Id == availableBook.Id);
        Assert.DoesNotContain(availableOnly.Items, b => b.Id == borrowedBook.Id);
        Assert.DoesNotContain(availableOnly.Items, b => b.Id == noCopyBook.Id);

        var unavailable = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?availability=unavailable&authorId={author.Id}");
        Assert.NotNull(unavailable);
        Assert.Contains(unavailable.Items, b => b.Id == borrowedBook.Id);
        Assert.Contains(unavailable.Items, b => b.Id == noCopyBook.Id);
        Assert.DoesNotContain(unavailable.Items, b => b.Id == availableBook.Id);

    }

    [Fact]
    public async Task Filter_AppliedBeforePagination_TotalCountReflectsFilters()
    {
        var author = await BookApiTestHelper.CreateAuthorAsync(_client, "Page Author");
        for (var i = 0; i < 3; i++)
        {
            await BookApiTestHelper.CreateBookAsync(_client, $"Paged {i}", $"978-pg-{i}", author.Id);
        }

        var page = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?authorId={author.Id}&page=1&pageSize=2");
        Assert.NotNull(page);
        Assert.Equal(2, page.Items.Count);
        Assert.True(page.TotalCount >= 3);
        Assert.True(page.TotalPages >= 2);
    }

  private async Task<BookDto> CreateBookWithPublisherAsync(
        string title,
        string isbn,
        Guid authorId,
        Guid publisherId)
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = title,
            Isbn = isbn,
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [authorId],
            CategoryIds = [],
            PublisherId = publisherId
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BookDto>())!;
    }

    private async Task<BookDto> CreateBookYearAsync(string title, string isbn, Guid authorId, int year)
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = title,
            Isbn = isbn,
            LanguageId = BookApiTestHelper.DefaultLanguageId,
            AuthorIds = [authorId],
            CategoryIds = [],
            PublicationYear = year
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BookDto>())!;
    }

    private async Task<BookDto> CreateBookLanguageAsync(string title, string isbn, Guid authorId, Guid languageId)
    {
        var response = await _client.PostAsJsonWithCsrfAsync("/api/books", new CreateBookRequest
        {
            Title = title,
            Isbn = isbn,
            LanguageId = languageId,
            AuthorIds = [authorId],
            CategoryIds = []
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BookDto>())!;
    }

    private async Task<CategoryDto> CreateCategoryAsync(string name, Guid? parentId = null)
    {
        var response = await _client.PostAsJsonWithCsrfAsync(
            "/api/categories",
            new CreateCategoryRequest
            {
                Name = $"{name} {Guid.NewGuid():N}",
                ParentCategoryId = parentId,
                SortOrder = 0
            });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CategoryDto>())!;
    }

    private async Task AssignCategoryAsync(Guid bookId, Guid categoryId)
    {
        var get = await _client.GetFromJsonAsync<BookDto>($"/api/books/{bookId}");
        Assert.NotNull(get);
        var authorIds = get.Authors.Select(a => a.Id).ToList();
        var categoryIds = get.Categories.Select(c => c.Id).ToList();
        categoryIds.Add(categoryId);
        var update = await _client.PutAsJsonWithCsrfAsync($"/api/books/{bookId}", new UpdateBookRequest
        {
            Title = get.Title,
            Isbn = get.Isbn,
            LanguageId = get.LanguageId,
            AuthorIds = authorIds,
            CategoryIds = categoryIds,
            PublicationYear = get.PublicationYear,
            PublisherId = get.PublisherId
        });
        update.EnsureSuccessStatusCode();
    }

    private async Task<BookCopyDto> AddCopyAsync(Guid bookId, string barcode)
    {
        var response = await _client.PostAsJsonWithCsrfAsync(
            $"/api/books/{bookId}/copies",
            new CreateBookCopyRequest { Barcode = barcode });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BookCopyDto>())!;
    }

    private async Task CheckoutCopyAsync(BookCopyDto copy)
    {
        var memberResponse = await _client.PostAsJsonWithCsrfAsync("/api/members", new CreateMemberRequest
        {
            MemberNumber = $"M-{Guid.NewGuid():N}"[..12],
            FirstName = "Search",
            LastName = "Member",
            Email = $"search-{Guid.NewGuid():N}@example.com"
        });
        memberResponse.EnsureSuccessStatusCode();
        var member = (await memberResponse.Content.ReadFromJsonAsync<MemberDto>())!;

        var checkout = await _client.PostAsJsonWithCsrfAsync(
            "/api/loans/checkout",
            new CheckoutRequest { MemberId = member.Id, BookCopyId = copy.Id });
        checkout.EnsureSuccessStatusCode();
    }

}