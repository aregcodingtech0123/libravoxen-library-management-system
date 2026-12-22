namespace Libravoxen.Application.Common.Pagination;

public sealed record PagedList<T>(IReadOnlyList<T> Items, int TotalCount);