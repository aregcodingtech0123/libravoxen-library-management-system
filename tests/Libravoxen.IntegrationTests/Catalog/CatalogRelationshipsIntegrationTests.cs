using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Catalog;

public class CatalogRelationshipsSqliteTests(LibravoxenWebApplicationFactory factory)
    : CatalogRelationshipsIntegrationTests(factory), IClassFixture<LibravoxenWebApplicationFactory>;

public class CatalogRelationshipsSqlServerTests(SqlServerWebApplicationFactory factory)
    : CatalogRelationshipsIntegrationTests(factory), IClassFixture<SqlServerWebApplicationFactory>;

public abstract class CatalogRelationshipsIntegrationTests
{
    private readonly IServiceProvider _services;

    protected CatalogRelationshipsIntegrationTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
    }

    [Fact]
    public async Task BookAuthor_AssignListOrderRemove_PreservesCoAuthorsOnScalarChange()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var authors = scope.ServiceProvider.GetRequiredService<IAuthorService>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var a1 = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = "Primary Writer" }, CancellationToken.None);
        var a2 = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = "Second Writer" }, CancellationToken.None);
        var a3 = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = "Third Writer" }, CancellationToken.None);

        var bookId = Guid.NewGuid();
        var book = TestBookEntities.NewBook("Relations", $"978-rel-{Guid.NewGuid():N}"[..18]);
        book.Id = bookId;
        db.Books.Add(book);
        await db.SaveChangesAsync();

        await bookAuthors.AssignAuthorAsync(bookId, a1.Id, 1, CancellationToken.None);
        await bookAuthors.AssignAuthorAsync(bookId, a2.Id, 2, CancellationToken.None);
        await bookAuthors.AssignAuthorAsync(bookId, a3.Id, 3, CancellationToken.None);

        var list = await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None);
        Assert.Equal(3, list.Count);
        Assert.Equal([1, 2, 3], list.Select(x => x.AuthorOrder).OrderBy(x => x).ToArray());

        await Assert.ThrowsAsync<ConflictException>(() =>
            bookAuthors.AssignAuthorAsync(bookId, a2.Id, 3, CancellationToken.None));

        var tracked = await db.Books.SingleAsync(b => b.Id == bookId);
        tracked.LegacyAuthor = "Primary Writer Revised";
        await db.SaveChangesAsync();

        var afterSync = await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None);
        Assert.Equal(3, afterSync.Count);
        Assert.Contains(afterSync, x => x.AuthorOrder == 2 && x.AuthorId == a2.Id);
        Assert.Contains(afterSync, x => x.AuthorOrder == 3 && x.AuthorId == a3.Id);

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"M-{Guid.NewGuid():N}"[..10],
            FirstName = "X",
            LastName = "Y",
            Email = $"m-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        Assert.Equal(3, (await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task Author_Delete_WhenReferenced_ThrowsConflict()
    {
        using var scope = _services.CreateScope();
        var authors = scope.ServiceProvider.GetRequiredService<IAuthorService>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var author = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = "Linked" }, CancellationToken.None);
        var other = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = "Other" }, CancellationToken.None);
        var bookId = Guid.NewGuid();
        var linkedBook = TestBookEntities.NewBook("T", $"978-ad-{Guid.NewGuid():N}"[..18]);
        linkedBook.Id = bookId;
        db.Books.Add(linkedBook);
        await db.SaveChangesAsync();
        await bookAuthors.AssignAuthorAsync(bookId, other.Id, 1, CancellationToken.None);
        await bookAuthors.AssignAuthorAsync(bookId, author.Id, 2, CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(() => authors.DeleteAsync(author.Id, CancellationToken.None));
        Assert.True(await db.BookAuthors.AnyAsync(ba => ba.AuthorId == author.Id));
    }

    [Fact]
    public async Task BookCategory_AssignList_Remove_PreservedOnDeactivate()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var categories = scope.ServiceProvider.GetRequiredService<Application.Catalog.Categories.ICategoryService>();
        var bookCategories = scope.ServiceProvider.GetRequiredService<IBookCategoryService>();

        var category = await categories.CreateAsync(
            new CreateCategoryRequest { Name = "Fiction" },
            CancellationToken.None);
        var bookId = Guid.NewGuid();
        var novel = TestBookEntities.NewBook("Novel", $"978-bc-{Guid.NewGuid():N}"[..18]);
        novel.Id = bookId;
        db.Books.Add(novel);
        await db.SaveChangesAsync();

        await bookCategories.AssignCategoryAsync(bookId, category.Id, CancellationToken.None);
        await Assert.ThrowsAsync<ConflictException>(() =>
            bookCategories.AssignCategoryAsync(bookId, category.Id, CancellationToken.None));

        Assert.Single(await bookCategories.ListCategoriesAsync(bookId, CancellationToken.None));

        await categories.DeactivateAsync(category.Id, CancellationToken.None);
        Assert.Single(await bookCategories.ListCategoriesAsync(bookId, CancellationToken.None));

        await bookCategories.RemoveCategoryAsync(bookId, category.Id, CancellationToken.None);
        Assert.Empty(await bookCategories.ListCategoriesAsync(bookId, CancellationToken.None));
    }
}