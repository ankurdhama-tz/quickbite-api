using QuickBite.Application.Common.Paging;
using QuickBite.Domain.Orders;

namespace QuickBite.Application.Orders;

/// <summary>Declared here (Application), implemented in Infrastructure with EF Core (C2).</summary>
public interface IOrderRepository
{
    void Add(Order order);

    /// <summary>Loaded for a status change (tracked). Lines are not loaded: changing the status doesn't need them.</summary>
    Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-11: the full order with restaurant and customer names, in ONE database round trip (AC3: no query per dish).
    /// Read models like this are projected straight from the database instead of loading whole entities.
    /// </summary>
    Task<OrderDetailsResponse?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>US-12: one customer's orders, newest first, filtered and paged in the database.</summary>
    Task<PagedResult<OrderSummaryResponse>> ListForCustomerAsync(
        Guid customerId, OrderHistoryQuery query, CancellationToken cancellationToken = default);
}
