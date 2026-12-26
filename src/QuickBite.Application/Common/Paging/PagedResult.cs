namespace QuickBite.Application.Common.Paging;

/// <summary>
/// One page of a list, plus the counts a client needs to draw "page 2 of 7". Used by every list endpoint.
/// A plain class with no EF Core in it, so Application and Api can use it freely (C2).
/// </summary>
public sealed record PagedResult<T>
{
    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalCount { get; }

    public PagedResult(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);

        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
    }

    // Integer "round up" division: 41 items at 20 per page = (41 + 19) / 20 = 3 pages. No floating point.
    public int TotalPages => (TotalCount + PageSize - 1) / PageSize;

    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;

    /// <summary>Turns a page of entities into a page of DTOs, keeping the counts.</summary>
    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) =>
        new(Items.Select(map).ToList(), Page, PageSize, TotalCount);
}
