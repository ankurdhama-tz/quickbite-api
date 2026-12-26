using QuickBite.Domain.Customers;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Restaurants;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Domain;

/// <summary>The self-validation rules of Restaurant, Dish and Customer.</summary>
public class EntityRulesTests
{
    // ---------- Restaurant (US-01) ----------

    [Fact]
    public void A_new_restaurant_starts_closed_with_a_trimmed_name()
    {
        var restaurant = Restaurant.Create("  Spice Route  ", "Pune", Now);

        Assert.False(restaurant.IsOpen);
        Assert.Equal("Spice Route", restaurant.Name);
        Assert.Equal(Now, restaurant.JoinedAt);
        Assert.NotEqual(Guid.Empty, restaurant.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_restaurant_needs_a_name(string? name)
    {
        Assert.Throws<ArgumentException>(() => Restaurant.Create(name!, "Pune", Now));
    }

    [Fact]
    public void A_restaurant_name_over_100_characters_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Restaurant.Create(new string('a', 101), "Pune", Now));
    }

    // ---------- Dish (US-05, US-06, US-07) ----------

    [Fact]
    public void A_new_dish_is_available_and_a_blank_description_becomes_null()
    {
        var dish = Dish.Create(Guid.CreateVersion7(), "Dal", "   ", 120m, DishCategory.MainCourse);

        Assert.True(dish.IsAvailable);
        Assert.Null(dish.Description);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("10000.01")]
    [InlineData("9.999")]       // more than 2 decimal places: rejected, never rounded
    public void An_invalid_price_is_refused(string price)
    {
        var value = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        Assert.ThrowsAny<ArgumentException>(() =>
            Dish.Create(Guid.CreateVersion7(), "Dal", null, value, DishCategory.MainCourse));
    }

    [Fact]
    public void A_failed_edit_leaves_the_dish_unchanged()
    {
        var dish = Dish.Create(Guid.CreateVersion7(), "Dal", null, 120m, DishCategory.MainCourse);

        // Valid new name, invalid price: the name must not be half-applied.
        Assert.ThrowsAny<ArgumentException>(() => dish.Update("Dal Tadka", null, 0m, DishCategory.MainCourse, isVegetarian: true));

        Assert.Equal("Dal", dish.Name);
        Assert.Equal(120m, dish.Price);
        Assert.False(dish.IsVegetarian);
    }

    [Fact]
    public void An_unknown_category_is_refused()
    {
        Assert.Throws<ArgumentException>(() =>
            Dish.Create(Guid.CreateVersion7(), "Dal", null, 120m, (DishCategory)999));
    }

    [Fact]
    public void A_dish_can_be_switched_off_and_on_sale()
    {
        var dish = DishFor(OpenRestaurant());

        dish.MarkUnavailable();
        Assert.False(dish.IsAvailable);

        dish.MarkAvailable();
        Assert.True(dish.IsAvailable);
    }

    // ---------- Customer (US-09) ----------

    [Fact]
    public void Customer_email_is_stored_in_lower_case()
    {
        var customer = Customer.Create("Asha Rao", "  Asha.Rao@Example.COM ", "9876543210", Now);

        Assert.Equal("asha.rao@example.com", customer.Email);
        Assert.Equal(Now, customer.JoinedAt);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Asha <asha@example.com>")]   // display-name form is refused
    public void An_invalid_email_is_refused(string email)
    {
        Assert.Throws<ArgumentException>(() => Customer.Create("Asha Rao", email, "9876543210", Now));
    }

    [Theory]
    [InlineData("98765")]            // too short
    [InlineData("98765432101")]      // too long
    [InlineData("98765-4321")]       // not only digits
    [InlineData("٩٨٧٦٥٤٣٢١٠")]       // Arabic-Indic digits: char.IsDigit says yes, IsAsciiDigit says no
    public void A_phone_that_is_not_exactly_10_digits_is_refused(string phone)
    {
        Assert.Throws<ArgumentException>(() => Customer.Create("Asha Rao", "asha@example.com", phone, Now));
    }
}
