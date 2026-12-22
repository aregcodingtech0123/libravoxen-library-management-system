namespace Libravoxen.Application.Common.Pagination;

/// <summary>
/// A single page of items plus pagination metadata.
/// </summary>
public sealed class PagedResult<T>
{
    /// <summary>Items on this page.</summary>
    public required IReadOnlyList<T> Items { get; init; }

    /// <summary>1-based page number.</summary>
    public required int Page { get; init; }

    /// <summary>Page size (1–100).</summary>
    public required int PageSize { get; init; }

    /// <summary>Total items across all pages.</summary>
    public required int TotalCount { get; init; }

    /// <summary>Total number of pages given <see cref="PageSize"/> and <see cref="TotalCount"/>.</summary>
    public required int TotalPages { get; init; }
}