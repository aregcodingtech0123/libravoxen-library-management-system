using Libravoxen.Application.Catalog.Relationships.Dtos;

namespace Libravoxen.Application.Catalog.Relationships;

public interface IBookCategoryService
{
    Task<IReadOnlyList<BookCategoryAssignmentDto>> ListCategoriesAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task AssignCategoryAsync(Guid bookId, Guid categoryId, CancellationToken cancellationToken = default);

    Task RemoveCategoryAsync(Guid bookId, Guid categoryId, CancellationToken cancellationToken = default);
}