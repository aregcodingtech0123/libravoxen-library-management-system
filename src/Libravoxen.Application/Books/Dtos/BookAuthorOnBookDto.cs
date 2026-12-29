namespace Libravoxen.Application.Books.Dtos;

public record BookAuthorOnBookDto(
    Guid Id,
    string DisplayName,
    int AuthorOrder,
    bool IsPrimary);