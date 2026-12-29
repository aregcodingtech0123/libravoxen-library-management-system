using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Catalog;

public class BookAuthorInvariantsSqliteTests(LibravoxenWebApplicationFactory factory)
    : BookAuthorInvariantsIntegrationTests(factory), IClassFixture<LibravoxenWebApplicationFactory>;

public class BookAuthorInvariantsSqlServerTests(SqlServerWebApplicationFactory factory)
    : BookAuthorInvariantsIntegrationTests(factory), IClassFixture<SqlServerWebApplicationFactory>;

public abstract class BookAuthorInvariantsIntegrationTests
{
    private readonly IServiceProvider _services;

    protected BookAuthorInvariantsIntegrationTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
    }

    [Fact]
    public async Task RemovePrimary_RenumbersAuthors_AndSyncsScalar()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var (bookId, authorIds) = await SeedThreeAuthorBookAsync(scope.ServiceProvider, db, "Alpha", "Beta", "Gamma");

        await bookAuthors.RemoveAuthorAsync(bookId, authorIds[0], CancellationToken.None);

        var list = await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None);
        Assert.Equal(2, list.Count);
        Assert.Equal([1, 2], list.Select(x => x.AuthorOrder).ToArray());
        Assert.Equal(authorIds[1], list[0].AuthorId);
        Assert.Equal(authorIds[2], list[1].AuthorId);
        Assert.Contains("Beta", list[0].DisplayName, StringComparison.Ordinal);
        Assert.True(list[0].AuthorOrder == 1);
    }

    [Fact]
    public async Task SwapSecondaryWithPrimary_UpdatesScalar_NoDuplicateOrders()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var (bookId, authorIds) = await SeedThreeAuthorBookAsync(scope.ServiceProvider, db, "Alpha", "Beta", "Gamma");

        await bookAuthors.ChangeAuthorOrderAsync(bookId, authorIds[1], 1, CancellationToken.None);

        var list = await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None);
        Assert.Equal([1, 2, 3], list.Select(x => x.AuthorOrder).OrderBy(x => x).ToArray());
        Assert.Equal(authorIds[1], list.Single(x => x.AuthorOrder == 1).AuthorId);
        Assert.Equal(authorIds[0], list.Single(x => x.AuthorOrder == 2).AuthorId);
        Assert.Equal(authorIds[2], list.Single(x => x.AuthorOrder == 3).AuthorId);
    }

    [Fact]
    public async Task MultiStepReorder_PreservesUniqueOrders()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var (bookId, authorIds) = await SeedThreeAuthorBookAsync(scope.ServiceProvider, db, "Alpha", "Beta", "Gamma");

        await bookAuthors.ChangeAuthorOrderAsync(bookId, authorIds[2], 2, CancellationToken.None);
        await bookAuthors.ChangeAuthorOrderAsync(bookId, authorIds[2], 1, CancellationToken.None);

        var list = await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None);
        Assert.Equal(authorIds[2], list.Single(x => x.AuthorOrder == 1).AuthorId);
        Assert.Equal(3, list.Select(x => x.AuthorOrder).Distinct().Count());
    }

    [Fact]
    public async Task RemoveSecondary_PreservesPrimaryAndScalar()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var (bookId, authorIds) = await SeedThreeAuthorBookAsync(scope.ServiceProvider, db, "Alpha", "Beta", "Gamma");

        await bookAuthors.RemoveAuthorAsync(bookId, authorIds[1], CancellationToken.None);

        var list = await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None);
        Assert.Equal(authorIds[0], list.Single(x => x.AuthorOrder == 1).AuthorId);
        Assert.Equal(authorIds[2], list.Single(x => x.AuthorOrder == 2).AuthorId);
    }

    [Fact]
    public async Task AssignToMultiAuthorBook_RespectsOrderAndConstraints()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var authors = scope.ServiceProvider.GetRequiredService<Application.Catalog.Authors.IAuthorService>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var (bookId, _) = await SeedThreeAuthorBookAsync(scope.ServiceProvider, db, "A", "B", "C");
        var fourth = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = "Delta" }, CancellationToken.None);

        await bookAuthors.AssignAuthorAsync(bookId, fourth.Id, 4, CancellationToken.None);
        Assert.Equal(4, (await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None)).Count);

        await Assert.ThrowsAsync<Application.Common.Exceptions.ConflictException>(() =>
            bookAuthors.AssignAuthorAsync(bookId, fourth.Id, 1, CancellationToken.None));
    }

    [Fact]
    public async Task SynchronizerRegression_UnrelatedSaveAndScalarUpdate_PreserveSecondaryAuthors()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var bookAuthors = scope.ServiceProvider.GetRequiredService<IBookAuthorService>();

        var (bookId, authorIds) = await SeedThreeAuthorBookAsync(scope.ServiceProvider, db, "Alpha", "Beta", "Gamma");

        db.Members.Add(new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = $"M-{Guid.NewGuid():N}"[..10],
            FirstName = "T",
            LastName = "U",
            Email = $"m-{Guid.NewGuid():N}@example.com",
            JoinedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        Assert.Equal(3, (await bookAuthors.ListAuthorsAsync(bookId, CancellationToken.None)).Count);

        var book = await db.Books.SingleAsync(b => b.Id == bookId);
        book.Title = book.Title + " (edited)";
        await db.SaveChangesAsync();

        var links = await db.BookAuthors.AsNoTracking().Where(ba => ba.BookId == bookId).ToListAsync();
        Assert.Equal(3, links.Count);
        Assert.Contains(links, l => l.AuthorId == authorIds[1] && l.AuthorOrder == 2);
        Assert.Contains(links, l => l.AuthorId == authorIds[2] && l.AuthorOrder == 3);
        Assert.False(await db.Authors
            .Where(a => authorIds.Contains(a.Id))
            .GroupBy(a => a.Id)
            .AnyAsync(g => g.Count() > 1));
    }

    private static async Task<(Guid BookId, Guid[] AuthorIds)> SeedThreeAuthorBookAsync(
        IServiceProvider services,
        LibravoxenDbContext db,
        string primaryName,
        string secondName,
        string thirdName)
    {
        var scopeSuffix = Guid.NewGuid().ToString("N")[..8];
        var scopedPrimary = $"{primaryName} {scopeSuffix}";
        var scopedSecond = $"{secondName} {scopeSuffix}";
        var scopedThird = $"{thirdName} {scopeSuffix}";

        var authors = services.GetRequiredService<Application.Catalog.Authors.IAuthorService>();
        var bookAuthors = services.GetRequiredService<IBookAuthorService>();

        var primary = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = scopedPrimary }, CancellationToken.None);
        var second = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = scopedSecond }, CancellationToken.None);
        var third = await authors.CreateAsync(new CreateAuthorRequest { DisplayName = scopedThird }, CancellationToken.None);

        var bookId = Guid.NewGuid();
        var book = TestBookEntities.NewBook("Invariants", $"978-inv-{Guid.NewGuid():N}"[..18]);
        book.Id = bookId;
        book.LegacyAuthor = scopedPrimary;
        db.Books.Add(book);
        await db.SaveChangesAsync();

        await bookAuthors.AssignAuthorAsync(bookId, primary.Id, 1, CancellationToken.None);
        await bookAuthors.AssignAuthorAsync(bookId, second.Id, 2, CancellationToken.None);
        await bookAuthors.AssignAuthorAsync(bookId, third.Id, 3, CancellationToken.None);

        return (bookId, [primary.Id, second.Id, third.Id]);
    }
}