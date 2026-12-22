using Libravoxen.Application.Common.Exceptions;

namespace Libravoxen.Application.Common.Pagination;

public static class PaginationValidator
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static int CalculateSkip(int page, int pageSize)
    {
        Validate(page, pageSize);

        var offset = (long)(page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new ValidationException("The requested page is too large for pagination.");
        }

        return (int)offset;
    }

    public static int CalculateTotalPages(int totalCount, int pageSize)
    {
        if (totalCount == 0)
        {
            return 0;
        }

        return (int)Math.Ceiling(totalCount / (double)pageSize);
    }

    public static PagedResult<T> Create<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalCount)
    {
        Validate(page, pageSize);

        return new PagedResult<T>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = CalculateTotalPages(totalCount, pageSize)
        };
    }

    public static void Validate(int page, int pageSize)
    {
        if (page < 1)
        {
            throw new ValidationException("page must be greater than or equal to 1.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            throw new ValidationException($"pageSize must be between 1 and {MaxPageSize}, inclusive.");
        }
    }
}