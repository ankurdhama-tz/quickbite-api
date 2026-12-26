using QuickBite.Application.Common.Paging;
using QuickBite.Domain.Dishes;

namespace QuickBite.Application.Dishes;

/// <summary>Declared here (Application), implemented in Infrastructure with EF Core (C2).</summary>
public interface IDishRepository
{
    /// <summary>Loaded for change: modify the returned entity, then call IUnitOfWork.SaveChangesAsync.</summary>
    Task<Dish?> GetByIdAsync(Guid dishId, CancellationToken cancellationToken = default);

    void Add(Dish dish);

    /// <summary>
    /// US-10: all the requested dishes in ONE query (WHERE "Id" IN (...)), never one query per dish (D8).
    /// Ids that don't exist are simply missing from the result.
    /// </summary>
    Task<IReadOnlyList<Dish>> GetManyAsync(IReadOnlyCollection<Guid> dishIds, CancellationToken cancellationToken = default);

    /// <summary>US-03 AC1: how many of this restaurant's dishes can be ordered right now.</summary>
    Task<int> CountAvailableAsync(Guid restaurantId, CancellationToken cancellationToken = default);

    /// <summary>US-08: one restaurant's dishes, filtered, sorted and paged in the database. Query already validated.</summary>
    Task<PagedResult<Dish>> ListMenuAsync(Guid restaurantId, MenuQuery query, CancellationToken cancellationToken = default);
}
