using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Application.Dishes;
using QuickBite.Domain.Common;
using QuickBite.Domain.Dishes;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Application;

/// <summary>US-05 to US-08 at the service level: real validators, fake repositories.</summary>
public class DishServiceTests
{
    private readonly InMemoryRestaurantRepository _restaurants = new();
    private readonly InMemoryDishRepository _dishes = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly DishService _service;

    private static readonly SaveDishRequest ValidDish = new("Paneer Tikka", null, 280.00m, DishCategory.Starter);

    public DishServiceTests()
    {
        _service = new DishService(
            _dishes, _restaurants, _unitOfWork,
            new SaveDishRequestValidator(),
            new SetDishAvailabilityRequestValidator(),
            new MenuQueryValidator(),
            NullLogger<DishService>.Instance);
    }

    [Fact]
    public async Task Add_creates_an_available_dish_and_saves()
    {
        var restaurant = OpenRestaurant();
        _restaurants.Items.Add(restaurant);

        var dish = await _service.AddAsync(restaurant.Id, ValidDish with { Description = "  Smoky  " });

        Assert.True(dish.IsAvailable);                                   // US-05 AC3
        Assert.Equal(restaurant.Id, dish.RestaurantId);
        Assert.Equal("Smoky", dish.Description);
        Assert.Single(_dishes.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task A_dish_added_without_the_vegetarian_flag_is_not_vegetarian()
    {
        // US-15: a Sprint 1 client never sends the flag, and must keep working.
        var restaurant = OpenRestaurant();
        _restaurants.Items.Add(restaurant);

        var dish = await _service.AddAsync(restaurant.Id, ValidDish);

        Assert.False(dish.IsVegetarian);
    }

    [Fact]
    public async Task A_dish_can_be_added_as_vegetarian_and_edited_back()
    {
        var restaurant = OpenRestaurant();
        _restaurants.Items.Add(restaurant);

        var added = await _service.AddAsync(restaurant.Id, ValidDish with { IsVegetarian = true });     // US-15 AC1
        var edited = await _service.UpdateAsync(restaurant.Id, added.Id, ValidDish with { IsVegetarian = false });

        Assert.True(added.IsVegetarian);
        Assert.False(edited.IsVegetarian);
        Assert.False(_dishes.Items.Single().IsVegetarian);
    }

    [Fact]
    public async Task Add_to_an_unknown_restaurant_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.AddAsync(Guid.CreateVersion7(), ValidDish));   // AC4
        Assert.Empty(_dishes.Items);
    }

    [Fact]
    public async Task Update_changes_the_dish()
    {
        var restaurant = OpenRestaurant();
        var dish = DishFor(restaurant);
        _restaurants.Items.Add(restaurant);
        _dishes.Items.Add(dish);

        var updated = await _service.UpdateAsync(restaurant.Id, dish.Id,
            new SaveDishRequest("Paneer Tikka (8 pcs)", "Bigger", 360m, DishCategory.MainCourse));

        Assert.Equal("Paneer Tikka (8 pcs)", updated.Name);
        Assert.Equal(360m, dish.Price);
        Assert.Equal(DishCategory.MainCourse, dish.Category);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task A_dish_of_another_restaurant_is_not_found_through_this_restaurant()
    {
        var mine = OpenRestaurant("Mine");
        var theirs = OpenRestaurant("Theirs");
        var theirDish = DishFor(theirs, "Their Dish", 100m);
        _restaurants.Items.AddRange([mine, theirs]);
        _dishes.Items.Add(theirDish);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.UpdateAsync(mine.Id, theirDish.Id, ValidDish));

        Assert.Equal("Their Dish", theirDish.Name);                      // untouched
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetAvailability_switches_the_flag(bool available)
    {
        var restaurant = OpenRestaurant();
        var dish = DishFor(restaurant);
        if (available) dish.MarkUnavailable();                           // start in the opposite state
        _restaurants.Items.Add(restaurant);
        _dishes.Items.Add(dish);

        var response = await _service.SetAvailabilityAsync(restaurant.Id, dish.Id, new SetDishAvailabilityRequest(available));

        Assert.Equal(available, response.IsAvailable);                   // US-07 AC1
        Assert.Single(_dishes.Items);                                    // AC2: never deleted
    }

    [Fact]
    public async Task Menu_of_an_unknown_restaurant_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.GetMenuAsync(Guid.CreateVersion7(), new MenuQuery()));     // US-08 AC4
    }

    // ---------- Validators ----------

    public static TheoryData<SaveDishRequest, string> InvalidDishes => new()
    {
        { ValidDish with { Name = " " }, "Name" },
        { ValidDish with { Name = new string('a', 101) }, "Name" },
        { ValidDish with { Description = new string('a', 501) }, "Description" },
        { ValidDish with { Price = null }, "Price" },
        { ValidDish with { Price = 0m }, "Price" },                      // AC2: greater than 0
        { ValidDish with { Price = 10_000.01m }, "Price" },              // AC2: at most 10,000
        { ValidDish with { Price = 9.999m }, "Price" },
        { ValidDish with { Category = null }, "Category" },
        { ValidDish with { Category = (DishCategory)999 }, "Category" }
    };

    [Theory]
    [MemberData(nameof(InvalidDishes))]
    public void Invalid_dish_requests_name_the_wrong_field(SaveDishRequest request, string field)
    {
        var result = new SaveDishRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == field);
    }

    [Fact]
    public void The_price_limits_themselves_are_allowed()
    {
        Assert.True(new SaveDishRequestValidator().Validate(ValidDish with { Price = 0.01m }).IsValid);
        Assert.True(new SaveDishRequestValidator().Validate(ValidDish with { Price = 10_000m }).IsValid);
    }

    [Theory]
    [InlineData("price", "desc", null, true)]
    [InlineData("NAME", null, "250", true)]
    [InlineData("rating", null, null, false)]          // US-08 AC2
    [InlineData(null, null, "0", false)]               // max price must be positive
    public void Menu_query_validation(string? sortBy, string? direction, string? maxPrice, bool valid)
    {
        var query = new MenuQuery
        {
            SortBy = sortBy,
            SortDirection = direction,
            MaxPrice = maxPrice is null ? null : decimal.Parse(maxPrice, System.Globalization.CultureInfo.InvariantCulture)
        };

        Assert.Equal(valid, new MenuQueryValidator().Validate(query).IsValid);
    }

    [Fact]
    public async Task An_invalid_menu_query_never_reaches_the_repository()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.GetMenuAsync(Guid.CreateVersion7(), new MenuQuery { PageSize = 0 }));
    }
}
