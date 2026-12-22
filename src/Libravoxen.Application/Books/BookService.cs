using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Books;

public class BookService(IBookRepository bookRepository, ILoanRepository loanRepository) : IBookService
{
    public async Task<PagedResult<BookDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var pageResult = await bookRepository.ListAsync(skip, pageSize, cancellationToken);
        var items = pageResult.Items.Select(MapToDto).ToList();
        return PaginationValidator.Create(items, page, pageSize, pageResult.TotalCount);
    }

    public async Task<BookDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var book = await bookRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Book '{id}' was not found.");

        return MapToDto(book);
    }

    public async Task<BookDto> CreateAsync(CreateBookRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await bookRepository.GetByIsbnAsync(request.Isbn.Trim(), cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException($"A book with ISBN '{request.Isbn}' already exists.");
        }

        var book = new Book
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Isbn = request.Isbn.Trim(),
            Author = request.Author.Trim(),
            PublicationYear = request.PublicationYear
        };

        await bookRepository.AddAsync(book, cancellationToken);
        await bookRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(book);
    }

    public async Task<BookDto> UpdateAsync(Guid id, UpdateBookRequest request, CancellationToken cancellationToken = default)
    {
        var book = await bookRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Book '{id}' was not found.");

        var isbn = request.Isbn.Trim();
        var otherWithIsbn = await bookRepository.GetByIsbnAsync(isbn, cancellationToken);
        if (otherWithIsbn is not null && otherWithIsbn.Id != id)
        {
            throw new ConflictException($"A book with ISBN '{isbn}' already exists.");
        }

        book.Title = request.Title.Trim();
        book.Isbn = isbn;
        book.Author = request.Author.Trim();
        book.PublicationYear = request.PublicationYear;

        bookRepository.Update(book);
        await bookRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(book);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var book = await bookRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Book '{id}' was not found.");

        if (await loanRepository.HasLoansForBookAsync(id, cancellationToken))
        {
            throw new ConflictException(
                "Cannot delete a book that has loan history. Historical loans must be preserved.");
        }

        foreach (var copy in book.Copies.ToList())
        {
            bookRepository.RemoveCopy(copy);
        }

        bookRepository.Remove(book);
        await bookRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task<BookCopyDto> AddCopyAsync(
        Guid bookId,
        CreateBookCopyRequest request,
        CancellationToken cancellationToken = default)
    {
        _ = await bookRepository.GetByIdAsync(bookId, cancellationToken)
            ?? throw new NotFoundException($"Book '{bookId}' was not found.");

        var barcode = request.Barcode.Trim();
        var existingCopy = await bookRepository.GetCopyByBarcodeAsync(barcode, cancellationToken);
        if (existingCopy is not null)
        {
            throw new ConflictException($"A copy with barcode '{barcode}' already exists.");
        }

        var copy = new BookCopy
        {
            Id = Guid.NewGuid(),
            BookId = bookId,
            Barcode = barcode
        };

        await bookRepository.AddCopyAsync(copy, cancellationToken);
        await bookRepository.SaveChangesAsync(cancellationToken);

        return new BookCopyDto(copy.Id, copy.BookId, copy.Barcode);
    }

    public async Task<IReadOnlyList<BookCopyDto>> GetCopiesAsync(
        Guid bookId,
        CancellationToken cancellationToken = default)
    {
        _ = await bookRepository.GetByIdAsync(bookId, cancellationToken)
            ?? throw new NotFoundException($"Book '{bookId}' was not found.");

        var copies = await bookRepository.GetCopiesByBookIdAsync(bookId, cancellationToken);
        return copies.Select(c => new BookCopyDto(c.Id, c.BookId, c.Barcode)).ToList();
    }

    private static BookDto MapToDto(Book book) =>
        new(
            book.Id,
            book.Title,
            book.Isbn,
            book.Author,
            book.PublicationYear,
            book.Copies.Count);
}