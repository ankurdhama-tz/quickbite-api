using QuickBite.Application.Common.Paging;
using QuickBite.Domain.Orders;

namespace QuickBite.Application.Orders;

// ---------- Requests ----------

/// <summary>US-10. Everything nullable so that a missing field reaches the validator and becomes a 400.</summary>
public sealed record PlaceOrderRequest(Guid? CustomerId, Guid? RestaurantId, IReadOnlyList<OrderLineRequest>? Items);

public sealed record OrderLineRequest(Guid? DishId, int? Quantity);

/// <summary>US-13. Body: { "status": "Preparing" }.</summary>
public sealed record ChangeOrderStatusRequest(OrderStatus? Status);

/// <summary>US-16. Body: { "reason": "Ordered by mistake" }. Nullable so that a missing reason is our own 400.</summary>
public sealed record CancelOrderRequest(string? Reason);

/// <summary>US-12 query string: ?status=Placed&amp;page=1&amp;pageSize=20 (always newest first).</summary>
public sealed record OrderHistoryQuery : IPagedQuery
{
    public OrderStatus? Status { get; init; }
    public int Page { get; init; } = PagingLimits.DefaultPage;
    public int PageSize { get; init; } = PagingLimits.DefaultPageSize;
}

// ---------- Responses ----------

/// <summary>US-11 AC1: everything about one order, including the restaurant's and customer's names.</summary>
public sealed record OrderDetailsResponse(
    Guid Id,
    OrderStatus Status,
    Guid RestaurantId,
    string RestaurantName,
    Guid CustomerId,
    string CustomerName,
    DateTimeOffset PlacedAt,
    DateTimeOffset LastStatusChangedAt,
    IReadOnlyList<OrderItemResponse> Items,
    decimal Subtotal,
    decimal DeliveryFee,
    decimal Total,
    string? CancellationReason,             // US-16 AC3: null unless cancelled with a reason
    DateTimeOffset? CancelledAt);

public sealed record OrderItemResponse(Guid DishId, string DishName, decimal UnitPrice, int Quantity, decimal LineTotal);

/// <summary>US-12 AC3: one row of the history, without the dish list.</summary>
public sealed record OrderSummaryResponse(
    Guid Id,
    Guid RestaurantId,
    string RestaurantName,
    int DishCount,
    decimal Total,
    OrderStatus Status,
    DateTimeOffset PlacedAt);

internal static class OrderMappings
{
    /// <summary>For an order we have in memory along with its restaurant's and customer's names (just placed).</summary>
    public static OrderDetailsResponse ToDetailsResponse(this Order o, string restaurantName, string customerName) =>
        new(o.Id, o.Status, o.RestaurantId, restaurantName, o.CustomerId, customerName, o.PlacedAt, o.LastStatusChangedAt,
            o.Items.Select(i => new OrderItemResponse(i.DishId, i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
            o.Subtotal, o.DeliveryFee, o.Total, o.CancellationReason, o.CancelledAt);
}
