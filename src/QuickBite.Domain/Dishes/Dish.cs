using QuickBite.Domain.Common;

namespace QuickBite.Domain.Dishes;

public class Dish : Entity
{
    // A dish points at its restaurant by Id, not by holding a Restaurant object.
    public Guid RestaurantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public DishCategory Category { get; private set; }
    public bool IsAvailable { get; private set; }

    /// <summary>US-15 (Sprint 2). Dishes that existed before Sprint 2 were migrated as false (AC2).</summary>
    public bool IsVegetarian { get; private set; }

    private Dish()
    {
    }

    // isVegetarian is optional here so Sprint 1 callers keep compiling and mean "not vegetarian".
    public static Dish Create(
        Guid restaurantId, string name, string? description, decimal price, DishCategory category, bool isVegetarian = false)
    {
        if (restaurantId == Guid.Empty)
            throw new ArgumentException("A restaurant is required.", nameof(restaurantId));

        var dish = new Dish
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurantId,
            IsAvailable = true        // US-05 AC3: a new dish is available by default
        };

        dish.Update(name, description, price, category, isVegetarian);   // same rules for create and edit (US-06 AC1)
        return dish;
    }

    // isVegetarian is required here: an edit replaces every field, so it must be stated, never silently reset.
    public void Update(string name, string? description, decimal price, DishCategory category, bool isVegetarian)
    {
        // Check everything first, then assign. A failed edit must not leave a half-changed dish.
        var validName = Guard.RequiredText(name, DomainLimits.DishNameMaxLength, nameof(name));
        var validDescription = Guard.OptionalText(description, DomainLimits.DishDescriptionMaxLength, nameof(description));
        var validPrice = ValidatePrice(price);

        if (!Enum.IsDefined(category))
            throw new ArgumentException("Unknown dish category.", nameof(category));

        Name = validName;
        Description = validDescription;
        Price = validPrice;
        Category = category;
        IsVegetarian = isVegetarian;      // US-15 AC1
    }

    public void MarkUnavailable() => IsAvailable = false;

    public void MarkAvailable() => IsAvailable = true;

    private static decimal ValidatePrice(decimal price)
    {
        if (price <= 0 || price > DomainLimits.DishMaxPrice)
            throw new ArgumentOutOfRangeException(nameof(price), price,
                $"Price must be greater than 0 and at most {DomainLimits.DishMaxPrice}.");

        // Reject instead of silently rounding: quietly changing a price is how money bugs start.
        if (decimal.Round(price, 2) != price)
            throw new ArgumentException("Price can have at most 2 decimal places.", nameof(price));

        return price;
    }
}
