using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Persistence;
using QuickBite.Application.Customers;
using QuickBite.Application.Dishes;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Common;
using QuickBite.Domain.Orders;

namespace QuickBite.Application.Orders;

public interface IOrderService
{
    Task<OrderDetailsResponse> PlaceAsync(PlaceOrderRequest request, CancellationToken cancellationToken = default);
    Task<OrderDetailsResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
    Task<PagedResult<OrderSummaryResponse>> ListForCustomerAsync(Guid customerId, OrderHistoryQuery query, CancellationToken cancellationToken = default);
    Task<OrderDetailsResponse> ChangeStatusAsync(Guid orderId, ChangeOrderStatusRequest request, CancellationToken cancellationToken = default);
    Task<OrderDetailsResponse> CancelAsync(Guid orderId, CancelOrderRequest request, CancellationToken cancellationToken = default);
}

/// <summary>The order use cases. The rules themselves live in the Order entity; this class gathers what it needs.</summary>
internal sealed class OrderService(
    IOrderRepository orders,
    ICustomerRepository customers,
    IRestaurantRepository restaurants,
    IDishRepository dishes,
    IUnitOfWork unitOfWork,
    IValidator<PlaceOrderRequest> placeValidator,
    IValidator<OrderHistoryQuery> historyValidator,
    IValidator<ChangeOrderStatusRequest> statusValidator,
    IValidator<CancelOrderRequest> cancelValidator,
    IOptionsSnapshot<DeliveryFeeOptions> deliveryFees,
    TimeProvider clock,
    ILogger<OrderService> logger) : IOrderService
{
    /// <summary>
    /// US-10. The order of the checks follows D5: the request alone (400) → things that must exist (404)
    /// → business rules on the loaded data (422, decided by Order.Place).
    /// </summary>
    public async Task<OrderDetailsResponse> PlaceAsync(PlaceOrderRequest request, CancellationToken cancellationToken = default)
    {
        await placeValidator.ValidateAndThrowAsync(request, cancellationToken);                 // 400 (AC2, AC3)

        var customerId = request.CustomerId!.Value;
        var restaurantId = request.RestaurantId!.Value;

        var customer = await customers.GetByIdAsync(customerId, cancellationToken)
            ?? throw new NotFoundException($"Customer {customerId} was not found.");            // 404 (AC4)
        var restaurant = await restaurants.GetByIdAsync(restaurantId, cancellationToken)
            ?? throw new NotFoundException($"Restaurant {restaurantId} was not found.");        // 404 (AC4)

        var lines = request.Items!.Select(i => new OrderLine(i.DishId!.Value, i.Quantity!.Value)).ToList();
        var requestedDishes = await dishes.GetManyAsync(lines.Select(l => l.DishId).ToList(), cancellationToken);   // one query (D8)

        // IOptionsSnapshot re-reads configuration for each request, so a changed fee applies to the next order (AC8).
        var order = Order.Place(customerId, restaurant, lines, requestedDishes, deliveryFees.Value.ToPolicy(), clock.GetUtcNow());   // 422 (AC5, AC6)

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Required by the assignment: structured log for "order placed". Every {Placeholder} becomes a searchable field.
        logger.LogInformation(
            "Order {OrderId} placed by customer {CustomerId} at restaurant {RestaurantId}: {DishCount} dishes, total {Total}",
            order.Id, customerId, restaurantId, order.Items.Count, order.Total);

        return order.ToDetailsResponse(restaurant.Name, customer.FullName);
    }

    public async Task<OrderDetailsResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        await orders.GetDetailsAsync(orderId, cancellationToken)
            ?? throw new NotFoundException($"Order {orderId} was not found.");                  // US-11 AC2

    /// <summary>US-12: newest first, optionally filtered by status, paged.</summary>
    public async Task<PagedResult<OrderSummaryResponse>> ListForCustomerAsync(
        Guid customerId, OrderHistoryQuery query, CancellationToken cancellationToken = default)
    {
        await historyValidator.ValidateAndThrowAsync(query, cancellationToken);

        // AC4: an unknown customer is a 404, but a known customer with no orders gets an empty page (200).
        // Without this check both cases would look the same: an empty list.
        if (!await customers.ExistsAsync(customerId, cancellationToken))
            throw new NotFoundException($"Customer {customerId} was not found.");

        return await orders.ListForCustomerAsync(customerId, query, cancellationToken);
    }

    /// <summary>
    /// US-13: the restaurant manager moves the order one step forward. The state machine lives in Order.MoveTo,
    /// which throws ConflictException (409) for a skip, a step backwards, or a final order (AC2, AC3).
    /// </summary>
    public async Task<OrderDetailsResponse> ChangeStatusAsync(
        Guid orderId, ChangeOrderStatusRequest request, CancellationToken cancellationToken = default)
    {
        await statusValidator.ValidateAndThrowAsync(request, cancellationToken);

        var order = await LoadForUpdateAsync(orderId, cancellationToken);
        var previous = order.Status;

        order.MoveTo(request.Status!.Value, clock.GetUtcNow());                                // records the time (AC4)
        await unitOfWork.SaveChangesAsync(cancellationToken);

        LogStatusChanged(order.Id, previous, order.Status);
        return await GetAsync(order.Id, cancellationToken);
    }

    /// <summary>
    /// US-14 + US-16: the customer cancels with a reason. Only while Placed; otherwise Order.Cancel throws a 409 saying why.
    /// </summary>
    public async Task<OrderDetailsResponse> CancelAsync(
        Guid orderId, CancelOrderRequest request, CancellationToken cancellationToken = default)
    {
        await cancelValidator.ValidateAndThrowAsync(request, cancellationToken);                // 400 (US-16 AC1)
        var order = await LoadForUpdateAsync(orderId, cancellationToken);                       // 404 (US-14 AC3)
        var previous = order.Status;

        order.Cancel(request.Reason!, clock.GetUtcNow());                                       // 409 (US-14 AC2)
        await unitOfWork.SaveChangesAsync(cancellationToken);

        LogStatusChanged(order.Id, previous, order.Status);
        return await GetAsync(order.Id, cancellationToken);
    }

    private async Task<Order> LoadForUpdateAsync(Guid orderId, CancellationToken cancellationToken) =>
        await orders.GetForUpdateAsync(orderId, cancellationToken)
            ?? throw new NotFoundException($"Order {orderId} was not found.");

    // Required by the assignment: structured log for "status changed". One template for moves and cancellations,
    // so a log search for NewStatus = "Cancelled" finds every cancellation.
    private void LogStatusChanged(Guid orderId, OrderStatus previous, OrderStatus current) =>
        logger.LogInformation("Order {OrderId} status changed from {PreviousStatus} to {NewStatus}", orderId, previous, current);
}
