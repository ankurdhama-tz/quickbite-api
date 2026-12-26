using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Persistence;
using QuickBite.Application.Customers;
using QuickBite.Application.Dishes;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Restaurants;

namespace QuickBite.UnitTests.Application;

// Hand-written fakes: tiny in-memory stand-ins for the repository interfaces. Because the services depend on
// interfaces (C2), tests can swap the real EF Core classes for these and run with no database at all.
// Filtering and sorting are NOT re-implemented here; that is EF Core's job and is checked against PostgreSQL.

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(1);
    }
}

internal sealed class InMemoryRestaurantRepository : IRestaurantRepository
{
    public List<Restaurant> Items { get; } = [];

    public Task<Restaurant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(r => r.Id == id));

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Any(r => r.Id == id));

    public void Add(Restaurant restaurant) => Items.Add(restaurant);

    public Task<PagedResult<Restaurant>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PagedResult<Restaurant>(Items.ToList(), query.Page, query.PageSize, Items.Count));
}

internal sealed class InMemoryDishRepository : IDishRepository
{
    public List<Dish> Items { get; } = [];

    public Task<Dish?> GetByIdAsync(Guid dishId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(d => d.Id == dishId));

    public void Add(Dish dish) => Items.Add(dish);

    public Task<PagedResult<Dish>> ListMenuAsync(Guid restaurantId, MenuQuery query, CancellationToken cancellationToken = default)
    {
        var menu = Items.Where(d => d.RestaurantId == restaurantId).ToList();
        return Task.FromResult(new PagedResult<Dish>(menu, query.Page, query.PageSize, menu.Count));
    }

    public Task<int> CountAvailableAsync(Guid restaurantId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Count(d => d.RestaurantId == restaurantId && d.IsAvailable));
}

internal sealed class InMemoryCustomerRepository : ICustomerRepository
{
    public List<Customer> Items { get; } = [];

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Any(c => c.Id == id));

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Any(c => c.Email == normalizedEmail));

    public void Add(Customer customer) => Items.Add(customer);
}
