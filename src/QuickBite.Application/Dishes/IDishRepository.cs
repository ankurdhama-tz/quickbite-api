using QuickBite.Domain.Dishes;

namespace QuickBite.Application.Dishes;

/// <summary>Declared here (Application), implemented in Infrastructure with EF Core (C2).</summary>
public interface IDishRepository
{
    /// <summary>US-03 AC1: how many of this restaurant's dishes can be ordered right now.</summary>
    Task<int> CountAvailableAsync(Guid restaurantId, CancellationToken cancellationToken = default);
}
