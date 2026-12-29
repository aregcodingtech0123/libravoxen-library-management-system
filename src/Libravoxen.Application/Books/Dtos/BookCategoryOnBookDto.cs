namespace Libravoxen.Application.Books.Dtos;

public record BookCategoryOnBookDto(
    Guid Id,
    string Name,
    Guid? ParentCategoryId);