using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Sorting;
using QuickBite.Application.Dishes;
using QuickBite.Domain.Dishes;

namespace QuickBite.Infrastructure.Persistence.Repositories;

internal sealed class DishRepository(QuickBiteDbContext db) : IDishRepository
{
    public Task<Dish?> GetByIdAsync(Guid dishId, CancellationToken cancellationToken = default) =>
        db.Dishes.FirstOrDefaultAsync(d => d.Id == dishId, cancellationToken);    // tracked: changes get saved

    public void Add(Dish dish) => db.Dishes.Add(dish);

    // Read-only here (the order copies name and price), so no tracking. Contains() becomes WHERE "Id" = ANY(@ids).
    public async Task<IReadOnlyList<Dish>> GetManyAsync(IReadOnlyCollection<Guid> dishIds, CancellationToken cancellationToken = default) =>
        await db.Dishes.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToListAsync(cancellationToken);

    public Task<int> CountAvailableAsync(Guid restaurantId, CancellationToken cancellationToken = default) =>
        db.Dishes.CountAsync(d => d.RestaurantId == restaurantId && d.IsAvailable, cancellationToken);

    public Task<PagedResult<Dish>> ListMenuAsync(Guid restaurantId, MenuQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<Dish> menu = db.Dishes.AsNoTracking().Where(d => d.RestaurantId == restaurantId);

        // US-08 AC1: each filter only when asked for.
        if (query.Category is DishCategory category)
            menu = menu.Where(d => d.Category == category);

        if (query.MaxPrice is decimal maxPrice)
            menu = menu.Where(d => d.Price <= maxPrice);

        if (query.VegetarianOnly is true)         // US-15 AC3
            menu = menu.Where(d => d.IsVegetarian);

        if (query.AvailableOnly is true)          // bool?: null and false both mean "show everything"
            menu = menu.Where(d => d.IsAvailable);

        var descending = SortDirections.IsDescending(query.SortDirection);
        var sorted = query.SortBy?.Trim().ToLowerInvariant() switch
        {
            MenuSortFields.Price => descending ? menu.OrderByDescending(d => d.Price) : menu.OrderBy(d => d.Price),
            _ => descending ? menu.OrderByDescending(d => d.Name) : menu.OrderBy(d => d.Name)
        };

        return sorted.ThenBy(d => d.Id).ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }
}
