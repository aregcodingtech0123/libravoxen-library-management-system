using Libravoxen.Application.Books;
using Libravoxen.Application.Catalog.Categories;
using Libravoxen.Application.Catalog.Relationships.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Relationships;

public class BookCategoryService(
    IBookRepository bookRepository,
    ICategoryRepository categoryRepository,
    IBookCategoryRepository bookCategoryRepository) : IBookCategoryService
{
    public async Task<IReadOnlyList<BookCategoryAssignmentDto>> ListCategoriesAsync(
        Guid bookId,
        CancellationToken cancellationToken = default)
    {
        await EnsureBookExistsAsync(bookId, cancellationToken);

        var links = await bookCategoryRepository.ListByBookIdAsync(bookId, cancellationToken);
        return links
            .OrderBy(l => l.Category.Name)
            .ThenBy(l => l.CategoryId)
            .Select(l => new BookCategoryAssignmentDto(l.CategoryId, l.Category.Name, l.Category.IsActive))
            .ToList();
    }

    public async Task AssignCategoryAsync(Guid bookId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        await EnsureBookExistsAsync(bookId, cancellationToken);
        _ = await categoryRepository.GetByIdAsync(categoryId, cancellationToken)
            ?? throw new NotFoundException($"Category '{categoryId}' was not found.");

        if (await bookCategoryRepository.GetLinkAsync(bookId, categoryId, cancellationToken) is not null)
        {
            throw new ConflictException("This category is already assigned to the book.");
        }

        await bookCategoryRepository.AddAsync(
            new BookCategory { BookId = bookId, CategoryId = categoryId },
            cancellationToken);
        await bookCategoryRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveCategoryAsync(Guid bookId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        await EnsureBookExistsAsync(bookId, cancellationToken);

        var link = await bookCategoryRepository.GetLinkAsync(bookId, categoryId, cancellationToken)
            ?? throw new NotFoundException("The category is not assigned to this book.");

        bookCategoryRepository.Remove(link);
        await bookCategoryRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureBookExistsAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (await bookRepository.GetByIdAsync(bookId, cancellationToken) is null)
        {
            throw new NotFoundException($"Book '{bookId}' was not found.");
        }
    }
}