using Libravoxen.Application.Books;
using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Relationships.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Relationships;

public class BookAuthorService(
    IBookRepository bookRepository,
    IAuthorRepository authorRepository,
    IBookAuthorRepository bookAuthorRepository) : IBookAuthorService
{
    public async Task<IReadOnlyList<BookAuthorAssignmentDto>> ListAuthorsAsync(
        Guid bookId,
        CancellationToken cancellationToken = default)
    {
        await EnsureBookExistsAsync(bookId, cancellationToken);

        var links = await bookAuthorRepository.ListByBookIdAsync(bookId, cancellationToken);
        return links
            .OrderBy(l => l.AuthorOrder)
            .Select(l => new BookAuthorAssignmentDto(l.AuthorId, l.Author.DisplayName, l.AuthorOrder))
            .ToList();
    }

    public async Task AssignAuthorAsync(
        Guid bookId,
        Guid authorId,
        int authorOrder,
        CancellationToken cancellationToken = default)
    {
        ValidateAuthorOrder(authorOrder);
        await EnsureBookExistsAsync(bookId, cancellationToken);
        _ = await authorRepository.GetByIdAsync(authorId, cancellationToken)
            ?? throw new NotFoundException($"Author '{authorId}' was not found.");

        if (await bookAuthorRepository.GetLinkAsync(bookId, authorId, cancellationToken) is not null)
        {
            throw new ConflictException("This author is already assigned to the book.");
        }

        if (await bookAuthorRepository.GetByBookAndOrderAsync(bookId, authorOrder, cancellationToken) is not null)
        {
            throw new ConflictException($"Author order {authorOrder} is already used for this book.");
        }

        await bookAuthorRepository.AddAsync(
            new BookAuthor { BookId = bookId, AuthorId = authorId, AuthorOrder = authorOrder },
            cancellationToken);
        await bookAuthorRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task ChangeAuthorOrderAsync(
        Guid bookId,
        Guid authorId,
        int authorOrder,
        CancellationToken cancellationToken = default)
    {
        ValidateAuthorOrder(authorOrder);
        await EnsureBookExistsAsync(bookId, cancellationToken);

        var link = await bookAuthorRepository.GetLinkAsync(bookId, authorId, cancellationToken)
            ?? throw new NotFoundException("The author is not assigned to this book.");

        if (link.AuthorOrder == authorOrder)
        {
            return;
        }

        var occupant = await bookAuthorRepository.GetByBookAndOrderAsync(bookId, authorOrder, cancellationToken);
        if (occupant is not null && occupant.AuthorId != authorId)
        {
            await bookAuthorRepository.ChangeAuthorOrderSafelyAsync(link, authorOrder, occupant, cancellationToken);
        }
        else
        {
            link.AuthorOrder = authorOrder;
            bookAuthorRepository.Update(link);
            await bookAuthorRepository.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task RemoveAuthorAsync(Guid bookId, Guid authorId, CancellationToken cancellationToken = default)
    {
        await EnsureBookExistsAsync(bookId, cancellationToken);

        var links = await bookAuthorRepository.ListByBookIdAsync(bookId, cancellationToken);
        var link = links.FirstOrDefault(l => l.AuthorId == authorId)
            ?? throw new NotFoundException("The author is not assigned to this book.");

        var book = await bookRepository.GetByIdAsync(bookId, cancellationToken)
            ?? throw new NotFoundException($"Book '{bookId}' was not found.");

        if (links.Count <= 1 && !book.BibliographicIncomplete)
        {
            throw new ConflictException("A book must retain at least one author unless bibliographic data is marked incomplete.");
        }

        bookAuthorRepository.Remove(link);

        var remaining = links.Where(l => l.AuthorId != authorId).OrderBy(l => l.AuthorOrder).ToList();
        for (var i = remaining.Count - 1; i >= 0; i--)
        {
            remaining[i].AuthorOrder = i + 1;
            bookAuthorRepository.Update(remaining[i]);
        }

        await bookAuthorRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureBookExistsAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (await bookRepository.GetByIdAsync(bookId, cancellationToken) is null)
        {
            throw new NotFoundException($"Book '{bookId}' was not found.");
        }
    }

    private static void ValidateAuthorOrder(int authorOrder)
    {
        if (authorOrder < 1)
        {
            throw new ValidationException("AuthorOrder must be a positive integer.");
        }
    }
}