using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.Application.Books;

/// <summary>Staff catalog book list filters (AND semantics between facets).</summary>
public sealed class BookSearchCriteria
{
    public int Page { get; init; } = PaginationValidator.DefaultPage;

    public int PageSize { get; init; } = PaginationValidator.DefaultPageSize;

    public string? Search { get; init; }

    public Guid? AuthorId { get; init; }

    public Guid? PublisherId { get; init; }

    public int? PublicationYear { get; init; }

    public int? PublicationYearFrom { get; init; }

    public int? PublicationYearTo { get; init; }

    public Guid? LanguageId { get; init; }

    public Guid? CategoryId { get; init; }

    /// <summary>When true (default), category filter includes active descendants. Ignored when <see cref="ExactCategory"/> is true.</summary>
    public bool IncludeDescendants { get; init; } = true;

    /// <summary>When true, only books directly tagged with <see cref="CategoryId"/> match.</summary>
    public bool ExactCategory { get; init; }

    public BookAvailabilityFilter? Availability { get; init; }

    /// <summary>Resolved category ids for filtering; populated by <see cref="BookService"/> before querying.</summary>
    public IReadOnlyList<Guid>? ResolvedCategoryIds { get; set; }
}