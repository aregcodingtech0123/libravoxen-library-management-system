using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Books;

public class BookRepositoryUniqueConstraintTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly IServiceProvider _services;

    public BookRepositoryUniqueConstraintTests(LibravoxenWebApplicationFactory factory)
    {
        _services = factory.Services;
    }

    [Fact]
    public async Task SaveChanges_WhenDuplicateIsbnInsertedAtDatabaseLevel_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBookRepository>();
        var dbContext = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var first = TestBookEntities.NewBook("First", "978-db-isbn");
        await repository.AddAsync(first, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);

        dbContext.Books.Add(TestBookEntities.NewBook("Second", "978-db-isbn"));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            repository.SaveChangesAsync(CancellationToken.None));

        Assert.Contains("ISBN", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(ex.InnerException);
    }

    [Fact]
    public async Task SaveChanges_WhenDuplicateBarcodeInsertedAtDatabaseLevel_ThrowsConflictException()
    {
        using var scope = _services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBookRepository>();
        var dbContext = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();

        var book = TestBookEntities.NewBook("Title", "978-db-barcode");
        await repository.AddAsync(book, CancellationToken.None);
        await repository.AddCopyAsync(new BookCopy
        {
            Id = Guid.NewGuid(),
            BookId = book.Id,
            Barcode = "DB-BARCODE-1"
        }, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);

        dbContext.BookCopies.Add(new BookCopy
        {
            Id = Guid.NewGuid(),
            BookId = book.Id,
            Barcode = "DB-BARCODE-1"
        });

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            repository.SaveChangesAsync(CancellationToken.None));

        Assert.Contains("barcode", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(ex.InnerException);
    }
}