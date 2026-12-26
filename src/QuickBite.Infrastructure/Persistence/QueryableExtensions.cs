using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common.Paging;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// The shared paging extension (D9). It lives in Infrastructure because it needs EF Core's CountAsync and
/// ToListAsync; repositories call it, and Application only ever sees the finished PagedResult (C2).
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Runs two SQL queries: a COUNT for the total, then the requested page with OFFSET/LIMIT.
    /// The paging happens in the database, so only one page of rows ever leaves it.
    /// The query must already be sorted (OrderBy): without a fixed order, page 2 could repeat rows from page 1.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, PagingLimits.MaxPageSize);

        var totalCount = await query.CountAsync(cancellationToken);

        // No rows, or a page past the end: skip the second query entirely.
        if (totalCount == 0 || (long)(page - 1) * pageSize >= totalCount)
            return new PagedResult<T>([], page, pageSize, totalCount);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, pageSize, totalCount);
    }
}
