using QuickBite.Domain.Common;
using QuickBite.Domain.Orders;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Domain;

/// <summary>US-10: placing an order.</summary>
public class OrderPlaceTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();

    [Fact]
    public void A_valid_order_is_Placed_with_snapshot_lines_and_correct_amounts()
    {
        // Arrange
        var restaurant = OpenRestaurant();
        var tikka = DishFor(restaurant, "Paneer Tikka", 250m);
        var lassi = DishFor(restaurant, "Sweet Lassi", 60m);
        OrderLine[] lines = [new(tikka.Id, 1), new(lassi.Id, 2)];

        // Act
        var order = Order.Place(CustomerId, restaurant, lines, [tikka, lassi], DefaultFees, Now);

        // Assert
        Assert.Equal(OrderStatus.Placed, order.Status);                 // AC10
        Assert.Equal(Now, order.PlacedAt);
        Assert.Equal(Now, order.LastStatusChangedAt);
        Assert.Equal(CustomerId, order.CustomerId);
        Assert.Equal(restaurant.Id, order.RestaurantId);

        var lassiLine = Assert.Single(order.Items, i => i.DishId == lassi.Id);
        Assert.Equal("Sweet Lassi", lassiLine.DishName);                // AC7 snapshot
        Assert.Equal(60m, lassiLine.UnitPrice);
        Assert.Equal(120m, lassiLine.LineTotal);                        // price x quantity

        Assert.Equal(370m, order.Subtotal);                             // 250 + 120
        Assert.Equal(40m, order.DeliveryFee);                           // under 500
        Assert.Equal(410m, order.Total);                                // AC9
    }

    [Fact]
    public void Delivery_is_free_when_the_subtotal_reaches_the_threshold()
    {
        var restaurant = OpenRestaurant();
        var thali = DishFor(restaurant, "Royal Thali", 250m);

        var order = Order.Place(CustomerId, restaurant, [new(thali.Id, 2)], [thali], DefaultFees, Now);

        Assert.Equal(500m, order.Subtotal);
        Assert.Equal(0m, order.DeliveryFee);
        Assert.Equal(500m, order.Total);
    }

    [Fact]
    public void Changing_a_dish_after_ordering_does_not_change_the_order()
    {
        var restaurant = OpenRestaurant();
        var tikka = DishFor(restaurant, "Paneer Tikka", 250m);
        var order = Order.Place(CustomerId, restaurant, [new(tikka.Id, 1)], [tikka], DefaultFees, Now);

        tikka.Update("Paneer Tikka Deluxe", null, 400m, tikka.Category, tikka.IsVegetarian);   // US-06 AC2

        var line = Assert.Single(order.Items);
        Assert.Equal("Paneer Tikka", line.DishName);
        Assert.Equal(250m, line.UnitPrice);
        Assert.Equal(290m, order.Total);
    }

    [Fact]
    public void A_closed_restaurant_is_a_business_rule_failure()
    {
        var restaurant = OpenRestaurant();
        var tikka = DishFor(restaurant);
        restaurant.Close();

        var ex = Assert.Throws<BusinessRuleException>(() =>
            Order.Place(CustomerId, restaurant, [new(tikka.Id, 1)], [tikka], DefaultFees, Now));

        Assert.Contains("closed", ex.Message);                          // AC5: the customer is told why
    }

    [Fact]
    public void Every_problem_dish_is_named_together()
    {
        var restaurant = OpenRestaurant();
        var good = DishFor(restaurant, "Dal Makhani");
        var soldOut = DishFor(restaurant, "Gulab Jamun");
        soldOut.MarkUnavailable();
        var otherRestaurantDish = DishFor(OpenRestaurant("Other Place"), "Masala Dosa");
        var missingDishId = Guid.CreateVersion7();

        OrderLine[] lines =
        [
            new(good.Id, 1), new(soldOut.Id, 1), new(otherRestaurantDish.Id, 1), new(missingDishId, 1)
        ];

        var ex = Assert.Throws<BusinessRuleException>(() =>
            Order.Place(CustomerId, restaurant, lines, [good, soldOut, otherRestaurantDish], DefaultFees, Now));

        // AC6: three problems, reported at once; the good dish is not listed.
        Assert.Equal(3, ex.Details.Count);
        Assert.Contains(ex.Details, d => d.Contains("Gulab Jamun") && d.Contains("unavailable"));
        Assert.Contains(ex.Details, d => d.Contains("Masala Dosa") && d.Contains("different restaurant"));
        Assert.Contains(ex.Details, d => d.Contains(missingDishId.ToString()));
        Assert.DoesNotContain(ex.Details, d => d.Contains("Dal Makhani"));
    }

    // Shape errors: the validator returns these as 400 first, so reaching the entity is a bug -> ArgumentException.
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void A_quantity_outside_1_to_10_is_refused(int quantity)
    {
        var restaurant = OpenRestaurant();
        var dish = DishFor(restaurant);

        Assert.Throws<ArgumentException>(() =>
            Order.Place(CustomerId, restaurant, [new(dish.Id, quantity)], [dish], DefaultFees, Now));
    }

    [Fact]
    public void An_order_with_no_dishes_is_refused()
    {
        var restaurant = OpenRestaurant();

        Assert.Throws<ArgumentException>(() =>
            Order.Place(CustomerId, restaurant, [], [], DefaultFees, Now));
    }

    [Fact]
    public void More_than_20_dishes_is_refused()
    {
        var restaurant = OpenRestaurant();
        var dishes = Enumerable.Range(1, 21).Select(i => DishFor(restaurant, $"Dish {i}")).ToList();
        var lines = dishes.Select(d => new OrderLine(d.Id, 1)).ToList();

        Assert.Throws<ArgumentException>(() =>
            Order.Place(CustomerId, restaurant, lines, dishes, DefaultFees, Now));
    }

    [Fact]
    public void The_same_dish_twice_is_refused()
    {
        var restaurant = OpenRestaurant();
        var dish = DishFor(restaurant);

        Assert.Throws<ArgumentException>(() =>
            Order.Place(CustomerId, restaurant, [new(dish.Id, 1), new(dish.Id, 2)], [dish], DefaultFees, Now));
    }
}
