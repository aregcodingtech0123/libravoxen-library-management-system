namespace Libravoxen.Application.Books.Dtos;

/// <summary>Book summary returned by the API. <see cref="CopyCount"/> is the total number of physical copies (not limited by list pagination).</summary>
public record BookDto(
    Guid Id,
    string Title,
    string Isbn,
    int? PublicationYear,
    Guid? PublisherId,
    BookPublisherSummaryDto? Publisher,
    Guid LanguageId,
    BookLanguageSummaryDto Language,
    IReadOnlyList<BookAuthorOnBookDto> Authors,
    IReadOnlyList<BookCategoryOnBookDto> Categories,
    bool BibliographicIncomplete,
    bool RequiresAuthorReview,
    int CopyCount);