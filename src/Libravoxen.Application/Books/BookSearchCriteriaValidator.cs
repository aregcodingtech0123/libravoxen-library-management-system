using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.Application.Books;

public static class BookSearchCriteriaValidator
{
    public static string? NormalizeSearch(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        return search.Trim();
    }

    public static BookAvailabilityFilter? ParseAvailability(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "available" => BookAvailabilityFilter.Available,
            "unavailable" => BookAvailabilityFilter.Unavailable,
            _ => throw new ValidationException("availability must be 'available' or 'unavailable'.")
        };
    }

    public static void Validate(BookSearchCriteria criteria)
    {
        PaginationValidator.Validate(criteria.Page, criteria.PageSize);
        ValidatePublicationYears(criteria);
    }

    private static void ValidatePublicationYears(BookSearchCriteria criteria)
    {
        if (criteria.PublicationYear is < 1)
        {
            throw new ValidationException("publicationYear must be a positive year when supplied.");
        }

        if (criteria.PublicationYearFrom is < 1)
        {
            throw new ValidationException("publicationYearFrom must be a positive year when supplied.");
        }

        if (criteria.PublicationYearTo is < 1)
        {
            throw new ValidationException("publicationYearTo must be a positive year when supplied.");
        }

        var hasExact = criteria.PublicationYear is not null;
        var hasRange = criteria.PublicationYearFrom is not null || criteria.PublicationYearTo is not null;
        if (hasExact && hasRange)
        {
            throw new ValidationException(
                "publicationYear cannot be combined with publicationYearFrom or publicationYearTo.");
        }

        if (criteria.PublicationYearFrom is not null
            && criteria.PublicationYearTo is not null
            && criteria.PublicationYearFrom > criteria.PublicationYearTo)
        {
            throw new ValidationException("publicationYearFrom must not be greater than publicationYearTo.");
        }
    }
}