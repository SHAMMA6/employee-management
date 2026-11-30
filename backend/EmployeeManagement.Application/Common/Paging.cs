namespace EmployeeManagement.Application.Common;

public enum SortDirection
{
    Asc,
    Desc,
}

/// <summary>Paging, sorting and search input (PLAN §6.1). Sort keys are checked against a per-endpoint whitelist.</summary>
public sealed record PagedRequest
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    /// <summary>1-based page number.</summary>
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;

    public string? SortBy { get; init; }

    public SortDirection SortDirection { get; init; } = SortDirection.Asc;

    public string? Search { get; init; }

    public int Skip => (Page - 1) * PageSize;

    /// <summary>Clamps page and page size into range and trims the search text.</summary>
    public PagedRequest Normalize() =>
        this with
        {
            Page = Math.Max(1, Page),
            PageSize = Math.Clamp(PageSize, 1, MaxPageSize),
            SortBy = string.IsNullOrWhiteSpace(SortBy) ? null : SortBy.Trim(),
            Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        };
}

/// <summary>A page of results: <c>{ items, page, pageSize, totalCount, totalPages }</c>.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
