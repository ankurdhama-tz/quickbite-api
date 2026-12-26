using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Sorting;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Repositories;

internal sealed class RestaurantRepository(QuickBiteDbContext db) : IRestaurantRepository
{
    public Task<Restaurant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Restaurants.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);   // tracked: changes get saved

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Restaurants.AnyAsync(r => r.Id == id, cancellationToken);              // SELECT EXISTS, no row loaded

    public void Add(Restaurant restaurant) => db.Restaurants.Add(restaurant);

    public Task<PagedResult<Restaurant>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken = default)
    {
        // AsNoTracking: read-only list, so EF skips the change-tracking bookkeeping.
        IQueryable<Restaurant> restaurants = db.Restaurants.AsNoTracking();

        // Each filter is added only if asked for. Nothing runs yet: this is still building one SQL statement.
        if (!string.IsNullOrWhiteSpace(query.City))
        {
            // Case-insensitive: "pune" finds "Pune". Translates to lower("City") = @city in SQL.
            var city = query.City.Trim().ToLower();
            restaurants = restaurants.Where(r => r.City.ToLower() == city);
        }

        if (query.IsOpen is bool isOpen)
            restaurants = restaurants.Where(r => r.IsOpen == isOpen);

        // D12: the sort field was whitelisted by the validator; here each allowed value maps to a typed expression.
        // User text never goes into the query itself.
        var descending = SortDirections.IsDescending(query.SortDirection);
        var sorted = query.SortBy?.Trim().ToLowerInvariant() switch
        {
            RestaurantSortFields.Joined => descending ? restaurants.OrderByDescending(r => r.JoinedAt) : restaurants.OrderBy(r => r.JoinedAt),
            _ => descending ? restaurants.OrderByDescending(r => r.Name) : restaurants.OrderBy(r => r.Name)
        };

        // Tie-breaker: two restaurants with the same name (or join time) still have a fixed order,
        // so a row can't appear on two pages or on none.
        return sorted.ThenBy(r => r.Id).ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }
}
