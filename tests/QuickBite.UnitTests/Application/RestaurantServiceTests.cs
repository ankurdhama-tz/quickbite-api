using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Common;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Restaurants;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Application;

/// <summary>US-01 to US-04 at the service level: real validators, fake repositories.</summary>
public class RestaurantServiceTests
{
    private readonly InMemoryRestaurantRepository _restaurants = new();
    private readonly InMemoryDishRepository _dishes = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly RestaurantService _service;

    // xUnit creates a new instance of this class for every test, so each test starts with empty fakes.
    public RestaurantServiceTests()
    {
        _service = new RestaurantService(
            _restaurants, _dishes, _unitOfWork,
            new CreateRestaurantRequestValidator(),
            new SetRestaurantStatusRequestValidator(),
            new RestaurantListQueryValidator(),
            new FixedTimeProvider(Now),
            NullLogger<RestaurantService>.Instance);
    }

    [Fact]
    public async Task Create_saves_a_closed_restaurant_and_returns_it()
    {
        var response = await _service.CreateAsync(new CreateRestaurantRequest("  Tandoor Express ", "Mumbai"));

        Assert.Equal("Tandoor Express", response.Name);
        Assert.False(response.IsOpen);                         // US-01 AC2
        Assert.Equal(Now, response.JoinedAt);                  // AC2: from the injected clock
        Assert.NotEqual(Guid.Empty, response.Id);              // AC3
        Assert.Single(_restaurants.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_with_missing_fields_is_a_validation_error_and_saves_nothing()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            _service.CreateAsync(new CreateRestaurantRequest(null, "  ")));

        Assert.Contains(ex.Errors, e => e.PropertyName == "Name");
        Assert.Contains(ex.Errors, e => e.PropertyName == "City");
        Assert.Empty(_restaurants.Items);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Get_counts_only_this_restaurants_available_dishes()
    {
        var restaurant = OpenRestaurant();
        var other = OpenRestaurant("Other");
        _restaurants.Items.AddRange([restaurant, other]);

        var soldOut = DishFor(restaurant, "Gulab Jamun");
        soldOut.MarkUnavailable();
        _dishes.Items.AddRange([DishFor(restaurant, "Dal"), DishFor(restaurant, "Naan"), soldOut, DishFor(other, "Dosa")]);

        var details = await _service.GetAsync(restaurant.Id);

        Assert.Equal(2, details.AvailableDishCount);           // US-03 AC1
    }

    [Fact]
    public async Task Get_unknown_restaurant_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.CreateVersion7()));   // US-03 AC2
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetStatus_opens_or_closes_and_saves(bool open)
    {
        var restaurant = Restaurant.Create("Spice Route", "Pune", Now);
        if (!open) restaurant.Open();                          // start in the opposite state
        _restaurants.Items.Add(restaurant);

        var response = await _service.SetStatusAsync(restaurant.Id, new SetRestaurantStatusRequest(open));

        Assert.Equal(open, response.IsOpen);                   // US-04 AC1
        Assert.Equal(open, restaurant.IsOpen);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task SetStatus_without_a_value_is_a_validation_error_not_a_silent_close()
    {
        var restaurant = OpenRestaurant();
        _restaurants.Items.Add(restaurant);

        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.SetStatusAsync(restaurant.Id, new SetRestaurantStatusRequest(null)));

        Assert.True(restaurant.IsOpen);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task SetStatus_on_unknown_restaurant_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.SetStatusAsync(Guid.CreateVersion7(), new SetRestaurantStatusRequest(true)));
    }

    [Theory]
    [InlineData("name", "asc", true)]
    [InlineData("JOINED", "DESC", true)]
    [InlineData(null, null, true)]                             // defaults
    [InlineData("city", null, false)]                          // US-02 AC2: anything else is rejected
    [InlineData("name", "sideways", false)]
    public void List_query_validation(string? sortBy, string? direction, bool valid)
    {
        var result = new RestaurantListQueryValidator().Validate(
            new RestaurantListQuery { SortBy = sortBy, SortDirection = direction });

        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public async Task List_with_an_unknown_sort_never_reaches_the_repository()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.ListAsync(new RestaurantListQuery { SortBy = "colour" }));
    }
}
