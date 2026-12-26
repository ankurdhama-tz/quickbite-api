using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Orders;
using QuickBite.Domain.Orders;

namespace QuickBite.Infrastructure.Persistence.Repositories;

internal sealed class OrderRepository(QuickBiteDbContext db) : IOrderRepository
{
    public void Add(Order order) => db.Orders.Add(order);    // its OrderItems are added with it (same aggregate)

    public Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<OrderDetailsResponse?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // A projection: EF Core turns this whole expression into ONE SQL statement. The restaurant and customer
        // come from JOINs, and the nested Items.Select becomes a LEFT JOIN on OrderItems in the same query.
        // Only the columns named here are read; no entity is tracked.
        var details =
            from o in db.Orders
            join r in db.Restaurants on o.RestaurantId equals r.Id
            join c in db.Customers on o.CustomerId equals c.Id
            where o.Id == id
            select new OrderDetailsResponse(
                o.Id,
                o.Status,
                r.Id,
                r.Name,
                c.Id,
                c.FullName,
                o.PlacedAt,
                o.LastStatusChangedAt,
                o.Items
                    .OrderBy(i => i.DishName)
                    .Select(i => new OrderItemResponse(i.DishId, i.DishName, i.UnitPrice, i.Quantity, i.LineTotal))
                    .ToList(),
                o.Subtotal,
                o.DeliveryFee,
                o.Total,
                o.CancellationReason,
                o.CancelledAt);

        return details.FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PagedResult<OrderSummaryResponse>> ListForCustomerAsync(
        Guid customerId, OrderHistoryQuery query, CancellationToken cancellationToken = default)
    {
        var history = db.Orders.Where(o => o.CustomerId == customerId);

        if (query.Status is OrderStatus status)                                   // US-12 AC2
            history = history.Where(o => o.Status == status);

        // US-12 AC1: newest first; the (CustomerId, PlacedAt) index serves exactly this. Id breaks ties.
        // AC3: a summary row with the dish count, not the dish list. Items.Count() becomes a COUNT subquery.
        var summaries =
            from o in history.OrderByDescending(o => o.PlacedAt).ThenByDescending(o => o.Id)
            join r in db.Restaurants on o.RestaurantId equals r.Id
            select new OrderSummaryResponse(o.Id, r.Id, r.Name, o.Items.Count(), o.Total, o.Status, o.PlacedAt);

        return summaries.ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }
}
