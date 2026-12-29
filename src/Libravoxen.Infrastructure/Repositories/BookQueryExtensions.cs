using Libravoxen.Application.Books;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories;

internal static class BookQueryExtensions
{
    public static IQueryable<Book> ApplySearchCriteria(
        this IQueryable<Book> query,
        LibravoxenDbContext dbContext,
        BookSearchCriteria criteria)
    {
        if (!string.IsNullOrEmpty(criteria.Search))
        {
            query = ApplyTextSearch(query, dbContext, criteria.Search);
        }

        if (criteria.AuthorId is not null)
        {
            var authorId = criteria.AuthorId.Value;
            query = query.Where(b => b.BookAuthors.Any(ba => ba.AuthorId == authorId));
        }

        if (criteria.PublisherId is not null)
        {
            var publisherId = criteria.PublisherId.Value;
            query = query.Where(b => b.PublisherId == publisherId);
        }

        if (criteria.LanguageId is not null)
        {
            var languageId = criteria.LanguageId.Value;
            query = query.Where(b => b.LanguageId == languageId);
        }

        if (criteria.PublicationYear is not null)
        {
            var year = criteria.PublicationYear.Value;
            query = query.Where(b => b.PublicationYear == year);
        }
        else
        {
            if (criteria.PublicationYearFrom is not null)
            {
                var from = criteria.PublicationYearFrom.Value;
                query = query.Where(b => b.PublicationYear != null && b.PublicationYear >= from);
            }

            if (criteria.PublicationYearTo is not null)
            {
                var to = criteria.PublicationYearTo.Value;
                query = query.Where(b => b.PublicationYear != null && b.PublicationYear <= to);
            }
        }

        if (criteria.ResolvedCategoryIds is { Count: > 0 } categoryIds)
        {
            query = query.Where(b => b.BookCategories.Any(bc => categoryIds.Contains(bc.CategoryId)));
        }

        if (criteria.Availability is not null)
        {
            query = criteria.Availability switch
            {
                BookAvailabilityFilter.Available => query.Where(b =>
                    b.Copies.Any(c =>
                        !dbContext.Loans.Any(l => l.BookCopyId == c.Id && l.ReturnedAtUtc == null))),
                BookAvailabilityFilter.Unavailable => query.Where(b =>
                    !b.Copies.Any(c =>
                        !dbContext.Loans.Any(l => l.BookCopyId == c.Id && l.ReturnedAtUtc == null))),
                _ => query
            };
        }

        return query;
    }

    private static IQueryable<Book> ApplyTextSearch(
        IQueryable<Book> query,
        LibravoxenDbContext dbContext,
        string search)
    {
        var isbnPattern = $"%{BookSearchLikeEscaper.Escape(search)}%";
        var isSqlServer = dbContext.Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer";

        if (isSqlServer)
        {
            return query.Where(b =>
                EF.Functions.Like(EF.Functions.Collate(b.Title, "Turkish_CI_AS"), isbnPattern)
                || EF.Functions.Like(b.Isbn, isbnPattern));
        }

        var titlePatterns = (TurkishSearchPatternExpander.RequiresVariantExpansion(search)
            ? TurkishSearchPatternExpander.LikePatterns(search)
            : TurkishSearchPatternExpander.BasicLikePatterns(search)).ToArray();
        if (titlePatterns.Length == 1)
        {
            var single = titlePatterns[0];
            return query.Where(b =>
                EF.Functions.Like(b.Title, single) || EF.Functions.Like(b.Isbn, isbnPattern));
        }

        var tp0 = titlePatterns[0];
        var tp1 = titlePatterns.Length > 1 ? titlePatterns[1] : tp0;
        var tp2 = titlePatterns.Length > 2 ? titlePatterns[2] : tp0;
        var tp3 = titlePatterns.Length > 3 ? titlePatterns[3] : tp0;
        var tp4 = titlePatterns.Length > 4 ? titlePatterns[4] : tp0;
        var tp5 = titlePatterns.Length > 5 ? titlePatterns[5] : tp0;
        var tp6 = titlePatterns.Length > 6 ? titlePatterns[6] : tp0;
        var tp7 = titlePatterns.Length > 7 ? titlePatterns[7] : tp0;
        var tp8 = titlePatterns.Length > 8 ? titlePatterns[8] : tp0;
        var tp9 = titlePatterns.Length > 9 ? titlePatterns[9] : tp0;
        var tp10 = titlePatterns.Length > 10 ? titlePatterns[10] : tp0;
        var tp11 = titlePatterns.Length > 11 ? titlePatterns[11] : tp0;
        var tp12 = titlePatterns.Length > 12 ? titlePatterns[12] : tp0;
        var tp13 = titlePatterns.Length > 13 ? titlePatterns[13] : tp0;
        var tp14 = titlePatterns.Length > 14 ? titlePatterns[14] : tp0;
        var tp15 = titlePatterns.Length > 15 ? titlePatterns[15] : tp0;
        var len = titlePatterns.Length;

        return query.Where(b =>
            EF.Functions.Like(b.Title, tp0)
            || (len > 1 && EF.Functions.Like(b.Title, tp1))
            || (len > 2 && EF.Functions.Like(b.Title, tp2))
            || (len > 3 && EF.Functions.Like(b.Title, tp3))
            || (len > 4 && EF.Functions.Like(b.Title, tp4))
            || (len > 5 && EF.Functions.Like(b.Title, tp5))
            || (len > 6 && EF.Functions.Like(b.Title, tp6))
            || (len > 7 && EF.Functions.Like(b.Title, tp7))
            || (len > 8 && EF.Functions.Like(b.Title, tp8))
            || (len > 9 && EF.Functions.Like(b.Title, tp9))
            || (len > 10 && EF.Functions.Like(b.Title, tp10))
            || (len > 11 && EF.Functions.Like(b.Title, tp11))
            || (len > 12 && EF.Functions.Like(b.Title, tp12))
            || (len > 13 && EF.Functions.Like(b.Title, tp13))
            || (len > 14 && EF.Functions.Like(b.Title, tp14))
            || (len > 15 && EF.Functions.Like(b.Title, tp15))
            || EF.Functions.Like(b.Isbn, isbnPattern));
    }
}