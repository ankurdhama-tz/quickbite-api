using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Application.Orders;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Application;

/// <summary>US-10 and US-11 at the service level: real validators and Order entity, fake repositories.</summary>
public class OrderServiceTests
{
    private readonly InMemoryRestaurantRepository _restaurants = new();
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly InMemoryDishRepository _dishes = new();
    private readonly InMemoryOrderRepository _orders;
    private readonly FakeUnitOfWork _unitOfWork = new();

    private readonly Restaurant _restaurant = OpenRestaurant("Spice Route");
    private readonly Customer _customer = Customer.Create("Asha Rao", "asha@example.com", "9876543210", Now);

    public OrderServiceTests()
    {
        _orders = new InMemoryOrderRepository(_restaurants, _customers);
        _restaurants.Items.Add(_restaurant);
        _customers.Items.Add(_customer);
    }

    private static readonly CancelOrderRequest Reason = new("Ordered by mistake");

    private OrderService CreateService(decimal fee = 40m, decimal threshold = 500m) => new(
        _orders, _customers, _restaurants, _dishes, _unitOfWork,
        new PlaceOrderRequestValidator(),
        new OrderHistoryQueryValidator(),
        new ChangeOrderStatusRequestValidator(),
        new CancelOrderRequestValidator(),
        new FakeOptionsSnapshot<DeliveryFeeOptions>(new DeliveryFeeOptions { Fee = fee, FreeDeliveryThreshold = threshold }),
        new FixedTimeProvider(Now),
        NullLogger<OrderService>.Instance);

    private PlaceOrderRequest RequestFor(params (Guid DishId, int Quantity)[] lines) =>
        new(_customer.Id, _restaurant.Id, lines.Select(l => new OrderLineRequest(l.DishId, l.Quantity)).ToList());

    [Fact]
    public async Task Place_saves_the_order_and_returns_full_details()
    {
        var tikka = DishFor(_restaurant, "Paneer Tikka", 280m);
        var naan = DishFor(_restaurant, "Butter Naan", 60m);
        _dishes.Items.AddRange([tikka, naan]);

        var order = await CreateService().PlaceAsync(RequestFor((tikka.Id, 1), (naan.Id, 2)));

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal("Spice Route", order.RestaurantName);
        Assert.Equal("Asha Rao", order.CustomerName);
        Assert.Equal(400m, order.Subtotal);
        Assert.Equal(40m, order.DeliveryFee);
        Assert.Equal(440m, order.Total);
        Assert.Equal(2, order.Items.Count);
        Assert.Single(_orders.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.Equal(1, _dishes.GetManyCalls);          // D8: all dishes in one call, never one per dish
    }

    [Fact]
    public async Task Place_uses_the_configured_fee_and_threshold()
    {
        var dish = DishFor(_restaurant, "Thali", 150m);
        _dishes.Items.Add(dish);
        var service = CreateService(fee: 25m, threshold: 300m);   // as if appsettings.json had been changed (AC8)

        var small = await service.PlaceAsync(RequestFor((dish.Id, 1)));     // 150 < 300
        var large = await service.PlaceAsync(RequestFor((dish.Id, 2)));     // 300 >= 300

        Assert.Equal(25m, small.DeliveryFee);
        Assert.Equal(0m, large.DeliveryFee);
    }

    [Fact]
    public async Task Unknown_customer_is_not_found_and_nothing_is_saved()
    {
        var dish = DishFor(_restaurant);
        _dishes.Items.Add(dish);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateService().PlaceAsync(
            new PlaceOrderRequest(Guid.CreateVersion7(), _restaurant.Id, [new OrderLineRequest(dish.Id, 1)])));   // AC4

        Assert.Empty(_orders.Items);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Unknown_restaurant_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateService().PlaceAsync(
            new PlaceOrderRequest(_customer.Id, Guid.CreateVersion7(), [new OrderLineRequest(Guid.CreateVersion7(), 1)])));
    }

    [Fact]
    public async Task A_closed_restaurant_is_a_business_rule_failure_and_nothing_is_saved()
    {
        var dish = DishFor(_restaurant);
        _dishes.Items.Add(dish);
        _restaurant.Close();

        await Assert.ThrowsAsync<BusinessRuleException>(() => CreateService().PlaceAsync(RequestFor((dish.Id, 1))));   // AC5

        Assert.Empty(_orders.Items);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Get_returns_the_order_and_unknown_is_not_found()
    {
        var dish = DishFor(_restaurant);
        _dishes.Items.Add(dish);
        var service = CreateService();
        var placed = await service.PlaceAsync(RequestFor((dish.Id, 3)));

        var fetched = await service.GetAsync(placed.Id);

        Assert.Equal(placed.Total, fetched.Total);
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(Guid.CreateVersion7()));   // US-11 AC2
    }

    // ---------- Request validation (400) ----------

    private static readonly Guid SomeId = Guid.CreateVersion7();

    private static List<OrderLineRequest> Lines(int count) =>
        Enumerable.Range(0, count).Select(_ => new OrderLineRequest(Guid.CreateVersion7(), 1)).ToList();

    public static TheoryData<PlaceOrderRequest, string> InvalidRequests => new()
    {
        { new PlaceOrderRequest(null, SomeId, Lines(1)), "CustomerId" },
        { new PlaceOrderRequest(SomeId, Guid.Empty, Lines(1)), "RestaurantId" },
        { new PlaceOrderRequest(SomeId, SomeId, null), "Items" },
        { new PlaceOrderRequest(SomeId, SomeId, Lines(0)), "Items" },                     // AC2: at least 1
        { new PlaceOrderRequest(SomeId, SomeId, Lines(21)), "Items" },                    // AC2: at most 20
        { new PlaceOrderRequest(SomeId, SomeId, [new(SomeId, 1), new(SomeId, 2)]), "Items" },      // AC3: repeated dish
        { new PlaceOrderRequest(SomeId, SomeId, [new(SomeId, 0)]), "Items[0].Quantity" },          // AC2: 1 to 10
        { new PlaceOrderRequest(SomeId, SomeId, [new(SomeId, 11)]), "Items[0].Quantity" },
        { new PlaceOrderRequest(SomeId, SomeId, [new(SomeId, null)]), "Items[0].Quantity" },
        { new PlaceOrderRequest(SomeId, SomeId, [new(Guid.Empty, 1)]), "Items[0].DishId" }
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Invalid_order_requests_name_the_wrong_field(PlaceOrderRequest request, string field)
    {
        var result = new PlaceOrderRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == field);
    }

    [Fact]
    public void Twenty_different_dishes_is_allowed()
    {
        Assert.True(new PlaceOrderRequestValidator().Validate(new PlaceOrderRequest(SomeId, SomeId, Lines(20))).IsValid);
    }

    [Fact]
    public async Task An_invalid_request_never_reaches_the_database()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateService().PlaceAsync(new PlaceOrderRequest(_customer.Id, _restaurant.Id, Lines(0))));

        Assert.Equal(0, _dishes.GetManyCalls);
    }

    // ---------- History (US-12) ----------

    [Fact]
    public async Task History_of_a_customer_with_no_orders_is_an_empty_page()
    {
        var page = await CreateService().ListForCustomerAsync(_customer.Id, new OrderHistoryQuery());   // AC4

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task History_of_an_unknown_customer_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateService().ListForCustomerAsync(Guid.CreateVersion7(), new OrderHistoryQuery()));      // AC4
    }

    [Fact]
    public async Task History_rows_carry_the_summary_fields()
    {
        var dish = DishFor(_restaurant, "Dal", 120m);
        _dishes.Items.Add(dish);
        var service = CreateService();
        await service.PlaceAsync(RequestFor((dish.Id, 2)));

        var row = Assert.Single((await service.ListForCustomerAsync(_customer.Id, new OrderHistoryQuery())).Items);

        Assert.Equal("Spice Route", row.RestaurantName);                    // AC3
        Assert.Equal(1, row.DishCount);
        Assert.Equal(280m, row.Total);                                      // 240 + 40 delivery
        Assert.Equal(OrderStatus.Placed, row.Status);
    }

    [Fact]
    public async Task History_with_an_unknown_status_value_is_a_validation_error()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateService().ListForCustomerAsync(_customer.Id, new OrderHistoryQuery { Status = (OrderStatus)99 }));
    }

    // ---------- Move forward (US-13) and cancel (US-14) ----------

    private async Task<Guid> PlaceAnOrderAsync(OrderService service)
    {
        var dish = DishFor(_restaurant);
        _dishes.Items.Add(dish);
        return (await service.PlaceAsync(RequestFor((dish.Id, 1)))).Id;
    }

    [Fact]
    public async Task ChangeStatus_moves_one_step_and_saves()
    {
        var service = CreateService();
        var orderId = await PlaceAnOrderAsync(service);
        var savesBefore = _unitOfWork.SaveCount;

        var order = await service.ChangeStatusAsync(orderId, new ChangeOrderStatusRequest(OrderStatus.Preparing));

        Assert.Equal(OrderStatus.Preparing, order.Status);                 // AC1
        Assert.Equal(savesBefore + 1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task ChangeStatus_skipping_a_step_is_a_conflict_and_saves_nothing()
    {
        var service = CreateService();
        var orderId = await PlaceAnOrderAsync(service);
        var savesBefore = _unitOfWork.SaveCount;

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ChangeStatusAsync(orderId, new ChangeOrderStatusRequest(OrderStatus.Delivered)));   // AC2

        Assert.Equal(savesBefore, _unitOfWork.SaveCount);
        Assert.Equal(OrderStatus.Placed, _orders.Items.Single().Status);
    }

    [Fact]
    public async Task ChangeStatus_without_a_status_is_a_validation_error()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateService().ChangeStatusAsync(Guid.CreateVersion7(), new ChangeOrderStatusRequest(null)));
    }

    [Fact]
    public async Task ChangeStatus_of_an_unknown_order_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateService().ChangeStatusAsync(Guid.CreateVersion7(), new ChangeOrderStatusRequest(OrderStatus.Preparing)));
    }

    [Fact]
    public async Task Cancel_a_Placed_order()
    {
        var service = CreateService();
        var orderId = await PlaceAnOrderAsync(service);

        var order = await service.CancelAsync(orderId, Reason);

        Assert.Equal(OrderStatus.Cancelled, order.Status);                 // US-14 AC1
        Assert.Equal("Ordered by mistake", order.CancellationReason);      // US-16 AC1 + AC3
        Assert.Equal(Now, order.CancelledAt);                              // AC2, from the injected clock
        Assert.Equal(2, _unitOfWork.SaveCount);                            // one save for placing, one for cancelling
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Cancel_without_a_reason_is_a_validation_error_and_nothing_is_saved(string? reason)
    {
        var service = CreateService();
        var orderId = await PlaceAnOrderAsync(service);
        var savesBefore = _unitOfWork.SaveCount;

        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CancelAsync(orderId, new CancelOrderRequest(reason)));

        Assert.Contains(ex.Errors, e => e.PropertyName == nameof(CancelOrderRequest.Reason));
        Assert.Equal(savesBefore, _unitOfWork.SaveCount);
        Assert.Equal(OrderStatus.Placed, _orders.Items.Single().Status);
    }

    [Fact]
    public async Task Cancel_with_a_reason_over_250_characters_is_a_validation_error()
    {
        var service = CreateService();
        var orderId = await PlaceAnOrderAsync(service);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CancelAsync(orderId, new CancelOrderRequest(new string('x', 251))));
    }

    [Fact]
    public async Task An_invalid_reason_is_a_400_even_for_an_unknown_order()
    {
        // Validation runs before the database is touched, as for every other request.
        await Assert.ThrowsAsync<ValidationException>(() =>
            CreateService().CancelAsync(Guid.CreateVersion7(), new CancelOrderRequest(null)));
    }

    [Fact]
    public async Task Cancel_after_preparation_started_is_a_conflict_that_says_why()
    {
        var service = CreateService();
        var orderId = await PlaceAnOrderAsync(service);
        await service.ChangeStatusAsync(orderId, new ChangeOrderStatusRequest(OrderStatus.Preparing));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CancelAsync(orderId, Reason));   // AC2

        Assert.Contains("Preparing", ex.Message);
    }

    [Fact]
    public async Task Cancel_an_unknown_order_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateService().CancelAsync(Guid.CreateVersion7(), Reason));   // AC3
    }
}
