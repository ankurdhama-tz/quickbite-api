namespace QuickBite.Domain.Common;

/// <summary>
/// Every size/amount limit from the assignment, written once.
/// Entities enforce them; validators in the Application layer reuse them.
/// </summary>
public static class DomainLimits
{
    // Restaurants (US-01)
    public const int RestaurantNameMaxLength = 100;

    // Dishes (US-05)
    public const int DishNameMaxLength = 100;
    public const int DishDescriptionMaxLength = 500;
    public const decimal DishMaxPrice = 10_000m;   // price must be > 0 and <= this

    // Customers (US-09)
    public const int CustomerPhoneLength = 10;

    // Orders (US-10)
    public const int MaxDishesPerOrder = 20;
    public const int MinQuantity = 1;
    public const int MaxQuantity = 10;
}
