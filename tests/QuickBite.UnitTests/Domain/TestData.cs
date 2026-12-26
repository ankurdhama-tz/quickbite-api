using QuickBite.Domain.Dishes;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;

namespace QuickBite.UnitTests.Domain;

/// <summary>
/// Small builders so each test only spells out what it is actually testing.
/// Everything else gets a sensible default.
/// </summary>
internal static class TestData
{
    // A fixed moment: tests never depend on the real clock (D11).
    public static readonly DateTimeOffset Now = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);

    public static readonly DeliveryFeePolicy DefaultFees = new(fee: 40m, freeDeliveryThreshold: 500m);

    public static Restaurant OpenRestaurant(string name = "Spice Route")
    {
        var restaurant = Restaurant.Create(name, "Pune", Now);
        restaurant.Open();
        return restaurant;
    }

    public static Dish DishFor(Restaurant restaurant, string name = "Paneer Tikka", decimal price = 250m)
        => Dish.Create(restaurant.Id, name, description: null, price, DishCategory.Starter);
}
