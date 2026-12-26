using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Persistence;
using Microsoft.Extensions.Options;
using QuickBite.Application.Customers;
using QuickBite.Application.Dishes;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Orders;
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

    public int GetManyCalls { get; private set; }

    public Task<IReadOnlyList<Dish>> GetManyAsync(IReadOnlyCollection<Guid> dishIds, CancellationToken cancellationToken = default)
    {
        GetManyCalls++;
        return Task.FromResult<IReadOnlyList<Dish>>(Items.Where(d => dishIds.Contains(d.Id)).ToList());
    }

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

/// <summary>Stands in for configuration: the test decides what the "appsettings" values are.</summary>
internal sealed class FakeOptionsSnapshot<T>(T value) : IOptionsSnapshot<T> where T : class
{
    public T Value => value;
    public T Get(string? name) => value;
}

internal sealed class InMemoryOrderRepository(InMemoryRestaurantRepository restaurants, InMemoryCustomerRepository customers)
    : IOrderRepository
{
    public List<Order> Items { get; } = [];

    public void Add(Order order) => Items.Add(order);

    public Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

    // The real one is a single SQL projection; here we build the same shape from the in-memory objects.
    public Task<OrderDetailsResponse?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var order = Items.FirstOrDefault(o => o.Id == id);
        if (order is null)
            return Task.FromResult<OrderDetailsResponse?>(null);

        var restaurantName = restaurants.Items.Single(r => r.Id == order.RestaurantId).Name;
        var customerName = customers.Items.Single(c => c.Id == order.CustomerId).FullName;
        return Task.FromResult<OrderDetailsResponse?>(new OrderDetailsResponse(
            order.Id, order.Status, order.RestaurantId, restaurantName, order.CustomerId, customerName,
            order.PlacedAt, order.LastStatusChangedAt,
            order.Items.Select(i => new OrderItemResponse(i.DishId, i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
            order.Subtotal, order.DeliveryFee, order.Total, order.CancellationReason, order.CancelledAt));
    }

    public Task<PagedResult<OrderSummaryResponse>> ListForCustomerAsync(
        Guid customerId, OrderHistoryQuery query, CancellationToken cancellationToken = default)
    {
        var rows = Items.Where(o => o.CustomerId == customerId)
            .Select(o => new OrderSummaryResponse(o.Id, o.RestaurantId,
                restaurants.Items.Single(r => r.Id == o.RestaurantId).Name, o.Items.Count, o.Total, o.Status, o.PlacedAt))
            .ToList();
        return Task.FromResult(new PagedResult<OrderSummaryResponse>(rows, query.Page, query.PageSize, rows.Count));
    }
}
