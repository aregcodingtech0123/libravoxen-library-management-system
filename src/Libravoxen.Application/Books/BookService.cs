using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Categories;
using Libravoxen.Application.Catalog.Languages;
using Libravoxen.Application.Catalog.Publishers;
using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Books;

public class BookService(
    IBookRepository bookRepository,
    ILoanRepository loanRepository,
    IReservationRepository reservationRepository,
    ILibravoxenTransactionCoordinator transactionCoordinator,
    IAuthorRepository authorRepository,
    IPublisherRepository publisherRepository,
    ICategoryRepository categoryRepository,
    ILanguageRepository languageRepository,
    IBookAuthorRepository bookAuthorRepository,
    IBookCategoryRepository bookCategoryRepository) : IBookService
{
    public async Task<PagedResult<BookDto>> ListAsync(
        BookSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        BookSearchCriteriaValidator.Validate(criteria);
        await EnsureFilterReferencesExistAsync(criteria, cancellationToken);
        await ResolveCategoryFilterAsync(criteria, cancellationToken);

        var skip = PaginationValidator.CalculateSkip(criteria.Page, criteria.PageSize);
        var pageResult = await bookRepository.ListAsync(criteria, skip, criteria.PageSize, cancellationToken);
        var items = pageResult.Items.Select(MapToDto).ToList();
        return PaginationValidator.Create(items, criteria.Page, criteria.PageSize, pageResult.TotalCount);
    }

    private async Task EnsureFilterReferencesExistAsync(
        BookSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        if (criteria.AuthorId is not null)
        {
            _ = await authorRepository.GetByIdAsync(criteria.AuthorId.Value, cancellationToken)
                ?? throw new NotFoundException($"Author '{criteria.AuthorId}' was not found.");
        }

        if (criteria.PublisherId is not null)
        {
            _ = await publisherRepository.GetByIdAsync(criteria.PublisherId.Value, cancellationToken)
                ?? throw new NotFoundException($"Publisher '{criteria.PublisherId}' was not found.");
        }

        if (criteria.LanguageId is not null)
        {
            if (!await languageRepository.ExistsAsync(criteria.LanguageId.Value, cancellationToken))
            {
                throw new NotFoundException($"Language '{criteria.LanguageId}' was not found.");
            }
        }

        if (criteria.CategoryId is not null)
        {
            _ = await categoryRepository.GetByIdAsync(criteria.CategoryId.Value, cancellationToken)
                ?? throw new NotFoundException($"Category '{criteria.CategoryId}' was not found.");
        }
    }

    private async Task ResolveCategoryFilterAsync(BookSearchCriteria criteria, CancellationToken cancellationToken)
    {
        if (criteria.CategoryId is null)
        {
            return;
        }

        var includeDescendants = criteria.IncludeDescendants && !criteria.ExactCategory;
        criteria.ResolvedCategoryIds = await categoryRepository.GetCategoryFilterIdsAsync(
            criteria.CategoryId.Value,
            includeDescendants,
            cancellationToken);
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

        var orderedAuthorIds = await ValidateAndNormalizeAuthorsAsync(request.AuthorIds, request.BibliographicIncomplete, cancellationToken);
        var categoryIds = await ValidateCategoriesAsync(request.CategoryIds, cancellationToken);
        await ValidateLanguageAsync(request.LanguageId, cancellationToken);
        await ValidatePublisherAsync(request.PublisherId, cancellationToken);

        var primaryDisplayName = await ResolvePrimaryDisplayNameAsync(orderedAuthorIds, cancellationToken);

        var book = new Book
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Isbn = request.Isbn.Trim(),
            PublicationYear = request.PublicationYear,
            PublisherId = request.PublisherId,
            LanguageId = request.LanguageId,
            BibliographicIncomplete = request.BibliographicIncomplete,
            RequiresAuthorReview = primaryDisplayName is not null
                && CatalogNameNormalizer.RequiresAuthorReview(primaryDisplayName)
        };

        await bookRepository.ExecuteInTransactionAsync(async cancellationToken =>
        {
            await bookRepository.AddAsync(book, cancellationToken);
            await bookRepository.SaveChangesAsync(cancellationToken);
            await bookAuthorRepository.ReplaceAuthorsForBookAsync(book.Id, orderedAuthorIds, cancellationToken);
            await bookCategoryRepository.ReplaceCategoriesForBookAsync(book.Id, categoryIds, cancellationToken);
        }, cancellationToken);

        var persisted = await bookRepository.GetByIdAsync(book.Id, cancellationToken)
            ?? throw new NotFoundException($"Book '{book.Id}' was not found.");

        return MapToDto(persisted);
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

        var orderedAuthorIds = await ValidateAndNormalizeAuthorsAsync(request.AuthorIds, request.BibliographicIncomplete, cancellationToken);
        var categoryIds = await ValidateCategoriesAsync(request.CategoryIds, cancellationToken);
        await ValidateLanguageAsync(request.LanguageId, cancellationToken);
        await ValidatePublisherAsync(request.PublisherId, cancellationToken);

        var primaryDisplayName = await ResolvePrimaryDisplayNameAsync(orderedAuthorIds, cancellationToken);

        book.Title = request.Title.Trim();
        book.Isbn = isbn;
        book.PublicationYear = request.PublicationYear;
        book.PublisherId = request.PublisherId;
        book.LanguageId = request.LanguageId;
        book.BibliographicIncomplete = request.BibliographicIncomplete;
        if (primaryDisplayName is not null)
        {
            book.RequiresAuthorReview = CatalogNameNormalizer.RequiresAuthorReview(primaryDisplayName);
        }

        bookRepository.Update(book);
        await bookRepository.ExecuteInTransactionAsync(async cancellationToken =>
        {
            await bookAuthorRepository.ReplaceAuthorsForBookAsync(book.Id, orderedAuthorIds, cancellationToken);
            await bookCategoryRepository.ReplaceCategoriesForBookAsync(book.Id, categoryIds, cancellationToken);
        }, cancellationToken);

        var persisted = await bookRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Book '{id}' was not found.");

        return MapToDto(persisted);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        transactionCoordinator.ExecuteInTransactionAsync(
            ct => DeleteInHostTransactionAsync(id, ct),
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);

    private async Task DeleteInHostTransactionAsync(Guid id, CancellationToken cancellationToken)
    {
        var book = await bookRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Book '{id}' was not found.");

        if (await loanRepository.HasLoansForBookAsync(id, cancellationToken))
        {
            throw new ConflictException(
                "Cannot delete a book that has loan history. Historical loans must be preserved.");
        }

        if (await reservationRepository.HasReservationsForBookAsync(id, cancellationToken))
        {
            throw new ConflictException(ReservationMessages.BookHasReservationHistory);
        }

        foreach (var copy in book.Copies)
        {
            if (await reservationRepository.HasReservationsForBookCopyAsync(copy.Id, cancellationToken))
            {
                throw new ConflictException(ReservationMessages.BookCopyHasReservationHistory);
            }
        }

        await reservationRepository.RemoveCounterIfExistsAsync(id, cancellationToken);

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

    private async Task<IReadOnlyList<Guid>> ValidateAndNormalizeAuthorsAsync(
        List<Guid>? authorIds,
        bool bibliographicIncomplete,
        CancellationToken cancellationToken)
    {
        if (authorIds is null)
        {
            throw new ValidationException("AuthorIds must be supplied.");
        }

        if (authorIds.Count != authorIds.Distinct().Count())
        {
            throw new ConflictException("Duplicate author assignments are not allowed.");
        }

        if (authorIds.Count == 0 && !bibliographicIncomplete)
        {
            throw new ValidationException("At least one author is required unless bibliographic data is marked incomplete.");
        }

        foreach (var authorId in authorIds)
        {
            _ = await authorRepository.GetByIdAsync(authorId, cancellationToken)
                ?? throw new NotFoundException($"Author '{authorId}' was not found.");
        }

        return authorIds;
    }

    private async Task<IReadOnlyList<Guid>> ValidateCategoriesAsync(
        List<Guid>? categoryIds,
        CancellationToken cancellationToken)
    {
        if (categoryIds is null)
        {
            throw new ValidationException("CategoryIds must be supplied.");
        }

        if (categoryIds.Count != categoryIds.Distinct().Count())
        {
            throw new ConflictException("Duplicate category assignments are not allowed.");
        }

        foreach (var categoryId in categoryIds)
        {
            _ = await categoryRepository.GetByIdAsync(categoryId, cancellationToken)
                ?? throw new NotFoundException($"Category '{categoryId}' was not found.");
        }

        return categoryIds;
    }

    private async Task ValidateLanguageAsync(Guid languageId, CancellationToken cancellationToken)
    {
        if (!await languageRepository.ExistsAsync(languageId, cancellationToken))
        {
            throw new NotFoundException($"Language '{languageId}' was not found.");
        }
    }

    private async Task ValidatePublisherAsync(Guid? publisherId, CancellationToken cancellationToken)
    {
        if (publisherId is null)
        {
            return;
        }

        _ = await publisherRepository.GetByIdAsync(publisherId.Value, cancellationToken)
            ?? throw new NotFoundException($"Publisher '{publisherId}' was not found.");
    }

    private async Task<string?> ResolvePrimaryDisplayNameAsync(
        IReadOnlyList<Guid> orderedAuthorIds,
        CancellationToken cancellationToken)
    {
        if (orderedAuthorIds.Count == 0)
        {
            return null;
        }

        var primary = await authorRepository.GetByIdAsync(orderedAuthorIds[0], cancellationToken);
        return primary!.DisplayName;
    }

    private static BookDto MapToDto(Book book)
    {
        var authors = book.BookAuthors
            .OrderBy(ba => ba.AuthorOrder)
            .Select(ba => new BookAuthorOnBookDto(
                ba.AuthorId,
                ba.Author.DisplayName,
                ba.AuthorOrder,
                ba.AuthorOrder == 1))
            .ToList();

        var categories = book.BookCategories
            .OrderBy(bc => bc.Category.Name)
            .ThenBy(bc => bc.CategoryId)
            .Select(bc => new BookCategoryOnBookDto(
                bc.CategoryId,
                bc.Category.Name,
                bc.Category.ParentCategoryId))
            .ToList();

        BookPublisherSummaryDto? publisher = book.PublisherId is null || book.Publisher is null
            ? null
            : new BookPublisherSummaryDto(book.Publisher.Id, book.Publisher.Name);

        var language = new BookLanguageSummaryDto(
            book.Language.Id,
            book.Language.IsoCode,
            book.Language.DisplayName);

        return new BookDto(
            book.Id,
            book.Title,
            book.Isbn,
            book.PublicationYear,
            book.PublisherId,
            publisher,
            book.LanguageId,
            language,
            authors,
            categories,
            book.BibliographicIncomplete,
            book.RequiresAuthorReview,
            book.Copies.Count);
    }
}