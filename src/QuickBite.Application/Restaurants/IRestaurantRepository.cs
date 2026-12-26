using QuickBite.Application.Common.Paging;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Application.Restaurants;

/// <summary>
/// Declared here (Application), implemented in Infrastructure with EF Core (C2). Returns entities or finished
/// pages, never IQueryable, so no EF Core leaks into this layer.
/// </summary>
public interface IRestaurantRepository
{
    /// <summary>Loaded for change: modify the returned entity, then call IUnitOfWork.SaveChangesAsync.</summary>
    Task<Restaurant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(Restaurant restaurant);

    /// <summary>Filtered, sorted and paged in the database. The query must already be validated.</summary>
    Task<PagedResult<Restaurant>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken = default);
}
