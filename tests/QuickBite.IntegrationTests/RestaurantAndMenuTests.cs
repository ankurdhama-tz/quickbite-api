using System.Net;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Dishes;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Dishes;
using QuickBite.Infrastructure.Persistence.Seeding;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>Sprint 1A (US-01 to US-08) over real HTTP and a real database.</summary>
public sealed class RestaurantAndMenuTests(QuickBiteApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task The_fresh_database_was_migrated_and_seeded()
    {
        // The fresh-clone rule: the container started empty; startup applied the migrations and seeded it.
        var spiceRoute = await ReadAsync<RestaurantDetailsResponse>(
            await Client.GetAsync($"/api/restaurants/{SeedIds.SpiceRoute}"), HttpStatusCode.OK);

        Assert.Equal("Spice Route", spiceRoute.Name);
        Assert.Equal(4, spiceRoute.AvailableDishCount);      // 5 seeded dishes, Gulab Jamun unavailable
    }

    [Fact]
    public async Task Onboarding_returns_201_with_a_Location_that_works_and_the_restaurant_starts_closed()
    {
        var response = await PostAsync("/api/restaurants", new { name = "  " + Unique("Tandoor") + " ", city = "Mumbai" });
        var created = await ReadAsync<RestaurantResponse>(response, HttpStatusCode.Created);   // US-01

        Assert.False(created.IsOpen);                                                          // AC2
        Assert.Equal(created.Name.Trim(), created.Name);
        Assert.NotNull(response.Headers.Location);                                             // AC3

        var fetched = await ReadAsync<RestaurantDetailsResponse>(
            await Client.GetAsync(response.Headers.Location), HttpStatusCode.OK);
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(0, fetched.AvailableDishCount);
    }

    [Fact]
    public async Task Onboarding_without_name_and_city_is_a_400_naming_both_fields()
    {
        var problem = await ReadProblemAsync(await PostAsync("/api/restaurants", new { city = "" }), HttpStatusCode.BadRequest);

        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("city", out _));
    }

    [Fact]
    public async Task Browsing_filters_by_city_ignoring_case_and_by_open_state()
    {
        var city = Unique("Town");
        var open = await CreateRestaurantAsync(open: true, city: city);
        var closed = await CreateRestaurantAsync(open: false, city: city);

        var all = await ReadAsync<PagedResult<RestaurantResponse>>(
            await Client.GetAsync($"/api/restaurants?city={Uri.EscapeDataString(city.ToUpperInvariant())}"), HttpStatusCode.OK);
        var onlyOpen = await ReadAsync<PagedResult<RestaurantResponse>>(
            await Client.GetAsync($"/api/restaurants?city={Uri.EscapeDataString(city)}&isOpen=true"), HttpStatusCode.OK);

        Assert.Equal(2, all.TotalCount);                                                      // US-02 AC1
        Assert.Equal([open.Id], onlyOpen.Items.Select(r => r.Id));
        Assert.Contains(all.Items, r => r.Id == closed.Id);                                   // US-04 AC2: closed still listed
    }

    [Fact]
    public async Task Browsing_pages_and_sorts_by_join_date()
    {
        var city = Unique("Paging Town");
        var first = await CreateRestaurantAsync(city: city);
        var second = await CreateRestaurantAsync(city: city);
        var third = await CreateRestaurantAsync(city: city);

        var page1 = await ReadAsync<PagedResult<RestaurantResponse>>(
            await Client.GetAsync($"/api/restaurants?city={Uri.EscapeDataString(city)}&sortBy=joined&sortDirection=desc&pageSize=2"),
            HttpStatusCode.OK);
        var page2 = await ReadAsync<PagedResult<RestaurantResponse>>(
            await Client.GetAsync($"/api/restaurants?city={Uri.EscapeDataString(city)}&sortBy=joined&sortDirection=desc&pageSize=2&page=2"),
            HttpStatusCode.OK);

        Assert.Equal([third.Id, second.Id], page1.Items.Select(r => r.Id));                  // newest first
        Assert.Equal([first.Id], page2.Items.Select(r => r.Id));
        Assert.Equal(3, page1.TotalCount);                                                    // US-02 AC3
        Assert.Equal(2, page1.TotalPages);
    }

    [Fact]
    public async Task Sorting_by_an_unknown_field_is_a_400()
    {
        var problem = await ReadProblemAsync(await Client.GetAsync("/api/restaurants?sortBy=colour"), HttpStatusCode.BadRequest);

        Assert.True(problem.GetProperty("errors").TryGetProperty("sortBy", out _));           // US-02 AC2
    }

    [Fact]
    public async Task An_unknown_restaurant_is_a_404()
    {
        await ReadProblemAsync(await Client.GetAsync($"/api/restaurants/{Guid.NewGuid()}"), HttpStatusCode.NotFound);   // US-03 AC2
    }

    [Fact]
    public async Task Status_without_a_value_is_a_400_not_a_silent_close()
    {
        var restaurant = await CreateRestaurantAsync(open: true);

        await ReadProblemAsync(await PatchAsync($"/api/restaurants/{restaurant.Id}/status", new { }), HttpStatusCode.BadRequest);

        var after = await ReadAsync<RestaurantDetailsResponse>(
            await Client.GetAsync($"/api/restaurants/{restaurant.Id}"), HttpStatusCode.OK);
        Assert.True(after.IsOpen);
    }

    [Fact]
    public async Task A_new_dish_is_available_and_an_invalid_one_is_a_400()
    {
        var restaurant = await CreateRestaurantAsync();

        var dish = await CreateDishAsync(restaurant.Id, 199.50m);
        var problem = await ReadProblemAsync(
            await PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Soup", price = 9.999m, category = 999 }),
            HttpStatusCode.BadRequest);

        Assert.True(dish.IsAvailable);                                                        // US-05 AC3
        Assert.True(problem.GetProperty("errors").TryGetProperty("price", out _));            // AC2
        Assert.True(problem.GetProperty("errors").TryGetProperty("category", out _));
    }

    [Fact]
    public async Task Adding_a_dish_to_an_unknown_restaurant_is_a_404()
    {
        await ReadProblemAsync(
            await PostAsync($"/api/restaurants/{Guid.NewGuid()}/dishes", new { name = "Soup", price = 100m, category = "Starter" }),
            HttpStatusCode.NotFound);                                                         // US-05 AC4
    }

    [Fact]
    public async Task Another_restaurants_dish_cannot_be_edited_through_this_restaurant()
    {
        var mine = await CreateRestaurantAsync();
        var theirs = await CreateRestaurantAsync();
        var theirDish = await CreateDishAsync(theirs.Id, 100m);

        await ReadProblemAsync(
            await PutAsync($"/api/restaurants/{mine.Id}/dishes/{theirDish.Id}", new { name = "Hijack", price = 1m, category = "Starter" }),
            HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Menu_filters_sorts_and_hides_unavailable_dishes_on_request()
    {
        var restaurant = await CreateRestaurantAsync();
        var cheap = await CreateDishAsync(restaurant.Id, 50m, category: DishCategory.Beverage);
        var mid = await CreateDishAsync(restaurant.Id, 150m, category: DishCategory.Starter);
        var soldOut = await CreateDishAsync(restaurant.Id, 120m, category: DishCategory.Starter);
        await CreateDishAsync(restaurant.Id, 900m, category: DishCategory.MainCourse);
        await ReadAsync<DishResponse>(await PatchAsync(
            $"/api/restaurants/{restaurant.Id}/dishes/{soldOut.Id}/availability", new { isAvailable = false }), HttpStatusCode.OK);

        var underTwoHundred = await ReadAsync<PagedResult<DishResponse>>(await Client.GetAsync(
            $"/api/restaurants/{restaurant.Id}/dishes?maxPrice=200&availableOnly=true&sortBy=price&sortDirection=desc"), HttpStatusCode.OK);
        var starters = await ReadAsync<PagedResult<DishResponse>>(await Client.GetAsync(
            $"/api/restaurants/{restaurant.Id}/dishes?category=Starter"), HttpStatusCode.OK);

        Assert.Equal([mid.Id, cheap.Id], underTwoHundred.Items.Select(d => d.Id));            // US-08 AC1 + AC2
        Assert.Equal(2, starters.TotalCount);                                                 // includes the unavailable one
    }

    [Fact]
    public async Task Dishes_can_be_marked_vegetarian_and_the_menu_filtered_to_them()
    {
        var restaurant = await CreateRestaurantAsync();
        var paneer = await ReadAsync<DishResponse>(await PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Paneer Tikka", price = 280m, category = "Starter", isVegetarian = true }), HttpStatusCode.Created);
        var chicken = await CreateDishAsync(restaurant.Id, 320m);            // a Sprint 1 body: no flag at all

        var vegetarian = await ReadAsync<PagedResult<DishResponse>>(await Client.GetAsync(
            $"/api/restaurants/{restaurant.Id}/dishes?vegetarianOnly=true"), HttpStatusCode.OK);
        var everything = await ReadAsync<PagedResult<DishResponse>>(await Client.GetAsync(
            $"/api/restaurants/{restaurant.Id}/dishes"), HttpStatusCode.OK);

        Assert.True(paneer.IsVegetarian);                                                     // US-15 AC1
        Assert.False(chicken.IsVegetarian);                                                   // old clients still work
        Assert.Equal([paneer.Id], vegetarian.Items.Select(d => d.Id));                        // AC3
        Assert.Equal(2, everything.TotalCount);                                               // no filter, no change
    }

    [Fact]
    public async Task The_menu_of_an_unknown_restaurant_is_a_404_and_an_unknown_sort_is_a_400()
    {
        await ReadProblemAsync(await Client.GetAsync($"/api/restaurants/{Guid.NewGuid()}/dishes"), HttpStatusCode.NotFound);     // AC4
        await ReadProblemAsync(await Client.GetAsync($"/api/restaurants/{SeedIds.SpiceRoute}/dishes?sortBy=rating"), HttpStatusCode.BadRequest);
    }
}
