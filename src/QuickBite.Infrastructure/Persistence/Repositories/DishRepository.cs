using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Dishes;

namespace QuickBite.Infrastructure.Persistence.Repositories;

internal sealed class DishRepository(QuickBiteDbContext db) : IDishRepository
{
    public Task<int> CountAvailableAsync(Guid restaurantId, CancellationToken cancellationToken = default) =>
        db.Dishes.CountAsync(d => d.RestaurantId == restaurantId && d.IsAvailable, cancellationToken);
}
