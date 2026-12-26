using QuickBite.Domain.Common;
using QuickBite.Domain.Orders;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Domain;

/// <summary>US-13 (move forward) and US-14 (cancel): the order state machine.</summary>
public class OrderStatusTests
{
    private static readonly DateTimeOffset Later = Now.AddMinutes(15);

    private static Order NewPlacedOrder()
    {
        var restaurant = OpenRestaurant();
        var dish = DishFor(restaurant);
        return Order.Place(Guid.CreateVersion7(), restaurant, [new(dish.Id, 1)], [dish], DefaultFees, Now);
    }

    // Walks the order forward until it reaches the wanted status, using only legal steps.
    private static Order OrderIn(OrderStatus status)
    {
        var order = NewPlacedOrder();
        if (status == OrderStatus.Cancelled)
        {
            order.Cancel("Ordered by mistake", Now);
            return order;
        }

        OrderStatus[] path = [OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered];
        foreach (var step in path.TakeWhile(s => s <= status))
            order.MoveTo(step, Now);
        return order;
    }

    [Fact]
    public void The_full_happy_path_moves_one_step_at_a_time()
    {
        var order = NewPlacedOrder();

        order.MoveTo(OrderStatus.Preparing, Later);
        Assert.Equal(OrderStatus.Preparing, order.Status);
        Assert.Equal(Later, order.LastStatusChangedAt);                 // AC4

        order.MoveTo(OrderStatus.OutForDelivery, Later.AddMinutes(10));
        order.MoveTo(OrderStatus.Delivered, Later.AddMinutes(30));

        Assert.Equal(OrderStatus.Delivered, order.Status);
        Assert.Equal(Later.AddMinutes(30), order.LastStatusChangedAt);
        Assert.Equal(Now, order.PlacedAt);                               // placed time never changes
    }

    [Theory]
    [InlineData(OrderStatus.Placed, OrderStatus.OutForDelivery)]        // skip
    [InlineData(OrderStatus.Placed, OrderStatus.Delivered)]             // skip two
    [InlineData(OrderStatus.Placed, OrderStatus.Placed)]                // stay
    [InlineData(OrderStatus.Preparing, OrderStatus.Placed)]             // backwards
    [InlineData(OrderStatus.OutForDelivery, OrderStatus.Preparing)]     // backwards
    public void Skipping_or_going_backwards_is_a_conflict(OrderStatus current, OrderStatus target)
    {
        var order = OrderIn(current);

        var ex = Assert.Throws<ConflictException>(() => order.MoveTo(target, Later));

        Assert.Equal(current, order.Status);                            // nothing changed
        Assert.Contains("next allowed status", ex.Message);             // AC2: says why
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void A_final_order_can_never_change_status(OrderStatus finalStatus)
    {
        var order = OrderIn(finalStatus);

        Assert.Throws<ConflictException>(() => order.MoveTo(OrderStatus.Preparing, Later));   // AC3
        Assert.Equal(finalStatus, order.Status);
    }

    [Fact]
    public void The_manager_cannot_cancel_through_MoveTo()
    {
        var order = NewPlacedOrder();

        Assert.Throws<ConflictException>(() => order.MoveTo(OrderStatus.Cancelled, Later));
        Assert.Equal(OrderStatus.Placed, order.Status);
    }

    [Fact]
    public void An_unknown_status_value_is_a_programming_error()
    {
        var order = NewPlacedOrder();

        Assert.Throws<ArgumentException>(() => order.MoveTo((OrderStatus)999, Later));
    }

    [Fact]
    public void A_Placed_order_can_be_cancelled()
    {
        var order = NewPlacedOrder();

        order.Cancel("  Changed my mind  ", Later);

        Assert.Equal(OrderStatus.Cancelled, order.Status);              // US-14 AC1
        Assert.Equal(Later, order.LastStatusChangedAt);
        Assert.Equal("Changed my mind", order.CancellationReason);      // US-16 AC1 (trimmed)
        Assert.Equal(Later, order.CancelledAt);                         // AC2
    }

    [Fact]
    public void A_new_order_has_no_cancellation_details()
    {
        var order = NewPlacedOrder();

        Assert.Null(order.CancellationReason);
        Assert.Null(order.CancelledAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Cancelling_without_a_reason_is_a_programming_error_and_changes_nothing(string? reason)
    {
        var order = NewPlacedOrder();

        Assert.Throws<ArgumentException>(() => order.Cancel(reason!, Later));

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Null(order.CancelledAt);
    }

    [Fact]
    public void A_reason_longer_than_250_characters_is_refused()
    {
        var order = NewPlacedOrder();

        Assert.Throws<ArgumentException>(() => order.Cancel(new string('x', 251), Later));
        order.Cancel(new string('x', 250), Later);                     // exactly at the limit is fine

        Assert.Equal(250, order.CancellationReason!.Length);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Cancelling_after_Placed_is_a_conflict_that_says_why(OrderStatus current)
    {
        var order = OrderIn(current);

        var ex = Assert.Throws<ConflictException>(() => order.Cancel("Too late?", Later));

        Assert.Contains(current.ToString(), ex.Message);                // US-14 AC2
        Assert.Equal(current, order.Status);
    }
}
