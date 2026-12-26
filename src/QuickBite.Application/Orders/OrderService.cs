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
}
