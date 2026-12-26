using System.Net;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Customers;
using QuickBite.Application.Dishes;
using QuickBite.Application.Orders;
using QuickBite.Domain.Orders;
using QuickBite.Infrastructure.Persistence.Seeding;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>Sprint 1B (US-09 to US-14) over real HTTP and a real database.</summary>
public sealed class CustomerAndOrderTests(QuickBiteApiFactory factory) : ApiTestBase(factory)
{
    private static object OrderBody(Guid customerId, Guid restaurantId, params (Guid DishId, int Quantity)[] lines) => new
    {
        customerId,
        restaurantId,
        items = lines.Select(l => new { dishId = l.DishId, quantity = l.Quantity }).ToArray()
    };

    private async Task<OrderDetailsResponse> PlaceAsync(Guid customerId, Guid restaurantId, params (Guid, int)[] lines) =>
        await ReadAsync<OrderDetailsResponse>(await PostAsync("/api/orders", OrderBody(customerId, restaurantId, lines)),
            HttpStatusCode.Created);

    // ---------- US-09 ----------

    [Fact]
    public async Task Sign_up_stores_a_lower_case_email_and_a_duplicate_in_any_case_is_a_409()
    {
        var email = $"{Guid.NewGuid():N}@Example.com";
        var created = await ReadAsync<CustomerResponse>(
            await PostAsync("/api/customers", new { fullName = "Asha", email, phone = "9876543210" }), HttpStatusCode.Created);

        var problem = await ReadProblemAsync(
            await PostAsync("/api/customers", new { fullName = "Other", email = email.ToUpperInvariant(), phone = "9123456780" }),
            HttpStatusCode.Conflict);                                                          // AC2

        Assert.Equal(email.ToLowerInvariant(), created.Email);
        Assert.Contains("already registered", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Sign_up_with_bad_email_and_phone_is_a_400()
    {
        var problem = await ReadProblemAsync(
            await PostAsync("/api/customers", new { fullName = "Bob", email = "a@", phone = "12345" }), HttpStatusCode.BadRequest);

        Assert.True(problem.GetProperty("errors").TryGetProperty("email", out _));            // AC1
        Assert.True(problem.GetProperty("errors").TryGetProperty("phone", out _));
    }

    // ---------- US-10 / US-11 ----------

    [Fact]
    public async Task Placing_an_order_returns_its_details_and_the_same_details_can_be_fetched()
    {
        var restaurant = await CreateRestaurantAsync();
        var tikka = await CreateDishAsync(restaurant.Id, 280m, "Paneer Tikka");
        var naan = await CreateDishAsync(restaurant.Id, 60m, "Butter Naan");
        var customer = await CreateCustomerAsync();

        var response = await PostAsync("/api/orders", OrderBody(customer.Id, restaurant.Id, (tikka.Id, 1), (naan.Id, 2)));
        var placed = await ReadAsync<OrderDetailsResponse>(response, HttpStatusCode.Created);
        var fetched = await ReadAsync<OrderDetailsResponse>(await Client.GetAsync(response.Headers.Location), HttpStatusCode.OK);

        Assert.Equal(OrderStatus.Placed, placed.Status);                                       // AC10
        Assert.Equal(400m, fetched.Subtotal);                                                  // AC9
        Assert.Equal(40m, fetched.DeliveryFee);
        Assert.Equal(440m, fetched.Total);
        Assert.Equal(restaurant.Name, fetched.RestaurantName);                                 // US-11 AC1
        Assert.Equal("Test Customer", fetched.CustomerName);
        var naanLine = Assert.Single(fetched.Items, i => i.DishId == naan.Id);
        Assert.Equal(120m, naanLine.LineTotal);
    }

    [Theory]
    [InlineData("320.00", "40.00", "360.00")]      // the assignment's delivery fee examples (default ₹40 / ₹500)
    [InlineData("499.99", "40.00", "539.99")]
    [InlineData("500.00", "0.00", "500.00")]
    public async Task Delivery_fee_examples_from_the_assignment(string price, string fee, string total)
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture));
        var customer = await CreateCustomerAsync();

        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        Assert.Equal(decimal.Parse(fee, System.Globalization.CultureInfo.InvariantCulture), order.DeliveryFee);      // AC8
        Assert.Equal(decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), order.Total);
    }

    [Fact]
    public async Task Viewing_an_order_takes_one_SQL_command_however_many_dishes_it_has()
    {
        var restaurant = await CreateRestaurantAsync();
        var customer = await CreateCustomerAsync();
        var lines = new List<(Guid, int)>();
        for (var i = 0; i < 5; i++)
            lines.Add(((await CreateDishAsync(restaurant.Id, 100m + i)).Id, 1));
        var order = await PlaceAsync(customer.Id, restaurant.Id, [.. lines]);

        Factory.SqlCommands.Reset();
        var fetched = await ReadAsync<OrderDetailsResponse>(await Client.GetAsync($"/api/orders/{order.Id}"), HttpStatusCode.OK);

        Assert.Equal(5, fetched.Items.Count);
        Assert.Equal(1, Factory.SqlCommands.Count);                                            // US-11 AC3: no N+1
    }

    [Fact]
    public async Task Editing_a_dish_after_ordering_does_not_change_the_saved_order()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 250m, "Dal Makhani");
        var customer = await CreateCustomerAsync();
        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        await ReadAsync<DishResponse>(await PutAsync($"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}",
            new { name = "Dal Makhani Deluxe", price = 400m, category = "MainCourse" }), HttpStatusCode.OK);

        // Read back from the database, not from memory: the snapshot really was stored (D2, US-06 AC2).
        var fetched = await ReadAsync<OrderDetailsResponse>(await Client.GetAsync($"/api/orders/{order.Id}"), HttpStatusCode.OK);
        var line = Assert.Single(fetched.Items);
        Assert.Equal("Dal Makhani", line.DishName);
        Assert.Equal(250m, line.UnitPrice);
        Assert.Equal(290m, fetched.Total);
    }

    [Fact]
    public async Task Ordering_from_a_closed_restaurant_is_a_422_that_says_so()
    {
        var customer = await CreateCustomerAsync();

        var problem = await ReadProblemAsync(
            await PostAsync("/api/orders", OrderBody(customer.Id, SeedIds.NightOwlCafe, (SeedIds.ClubSandwich, 1))),
            HttpStatusCode.UnprocessableEntity);                                               // AC5

        Assert.Contains("closed", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Problem_dishes_are_a_422_that_names_each_one()
    {
        var customer = await CreateCustomerAsync();

        var problem = await ReadProblemAsync(await PostAsync("/api/orders", OrderBody(customer.Id, SeedIds.SpiceRoute,
                (SeedIds.PaneerTikka, 1), (SeedIds.GulabJamun, 1), (SeedIds.MasalaDosa, 1))),
            HttpStatusCode.UnprocessableEntity);                                               // AC6

        var problems = problem.GetProperty("problems").EnumerateArray().Select(p => p.GetString()!).ToList();
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("Gulab Jamun") && p.Contains("unavailable"));
        Assert.Contains(problems, p => p.Contains("Masala Dosa") && p.Contains("different restaurant"));
    }

    [Fact]
    public async Task Request_shape_errors_are_400s()
    {
        var customer = await CreateCustomerAsync();

        var repeated = await ReadProblemAsync(await PostAsync("/api/orders",
            OrderBody(customer.Id, SeedIds.SpiceRoute, (SeedIds.PaneerTikka, 1), (SeedIds.PaneerTikka, 2))), HttpStatusCode.BadRequest);
        var tooMany = await ReadProblemAsync(await PostAsync("/api/orders",
            OrderBody(customer.Id, SeedIds.SpiceRoute, (SeedIds.PaneerTikka, 11))), HttpStatusCode.BadRequest);
        await ReadProblemAsync(await PostAsync("/api/orders", OrderBody(customer.Id, SeedIds.SpiceRoute)), HttpStatusCode.BadRequest);

        Assert.True(repeated.GetProperty("errors").TryGetProperty("items", out _));            // AC3
        Assert.True(tooMany.GetProperty("errors").TryGetProperty("items[0].quantity", out _)); // AC2
    }

    [Fact]
    public async Task Unknown_customer_or_restaurant_is_a_404_and_unknown_order_is_a_404()
    {
        var customer = await CreateCustomerAsync();

        await ReadProblemAsync(await PostAsync("/api/orders",
            OrderBody(Guid.NewGuid(), SeedIds.SpiceRoute, (SeedIds.PaneerTikka, 1))), HttpStatusCode.NotFound);       // AC4
        await ReadProblemAsync(await PostAsync("/api/orders",
            OrderBody(customer.Id, Guid.NewGuid(), (SeedIds.PaneerTikka, 1))), HttpStatusCode.NotFound);
        await ReadProblemAsync(await Client.GetAsync($"/api/orders/{Guid.NewGuid()}"), HttpStatusCode.NotFound);   // US-11 AC2
    }

    // ---------- US-12 ----------

    [Fact]
    public async Task History_is_newest_first_filterable_and_empty_for_a_new_customer()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 100m);
        var customer = await CreateCustomerAsync();
        var older = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));
        var newer = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 2));
        await ReadAsync<OrderDetailsResponse>(await PostAsync($"/api/orders/{older.Id}/cancel", Reason), HttpStatusCode.OK);

        var all = await ReadAsync<PagedResult<OrderSummaryResponse>>(
            await Client.GetAsync($"/api/customers/{customer.Id}/orders"), HttpStatusCode.OK);
        var cancelled = await ReadAsync<PagedResult<OrderSummaryResponse>>(
            await Client.GetAsync($"/api/customers/{customer.Id}/orders?status=Cancelled"), HttpStatusCode.OK);
        var someoneNew = await CreateCustomerAsync();
        var empty = await ReadAsync<PagedResult<OrderSummaryResponse>>(
            await Client.GetAsync($"/api/customers/{someoneNew.Id}/orders"), HttpStatusCode.OK);

        Assert.Equal([newer.Id, older.Id], all.Items.Select(o => o.Id));                     // AC1
        Assert.Equal([older.Id], cancelled.Items.Select(o => o.Id));                          // AC2
        Assert.Equal(restaurant.Name, all.Items[0].RestaurantName);                           // AC3
        Assert.Equal(1, all.Items[0].DishCount);
        Assert.Empty(empty.Items);                                                            // AC4
        await ReadProblemAsync(await Client.GetAsync($"/api/customers/{Guid.NewGuid()}/orders"), HttpStatusCode.NotFound);
    }

    // ---------- US-13 / US-14 ----------

    [Fact]
    public async Task An_order_moves_one_step_at_a_time_and_a_late_cancellation_is_refused()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 100m);
        var customer = await CreateCustomerAsync();
        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));
        var url = $"/api/orders/{order.Id}";

        var skip = await ReadProblemAsync(await PatchAsync($"{url}/status", new { status = "Delivered" }), HttpStatusCode.Conflict);   // AC2
        var preparing = await ReadAsync<OrderDetailsResponse>(await PatchAsync($"{url}/status", new { status = "Preparing" }), HttpStatusCode.OK);
        var lateCancel = await ReadProblemAsync(await PostAsync($"{url}/cancel", Reason), HttpStatusCode.Conflict);   // US-14 AC2
        await ReadAsync<OrderDetailsResponse>(await PatchAsync($"{url}/status", new { status = "OutForDelivery" }), HttpStatusCode.OK);
        var delivered = await ReadAsync<OrderDetailsResponse>(await PatchAsync($"{url}/status", new { status = "Delivered" }), HttpStatusCode.OK);
        await ReadProblemAsync(await PatchAsync($"{url}/status", new { status = "Preparing" }), HttpStatusCode.Conflict);   // AC3: final

        Assert.Contains("next allowed status is Preparing", skip.GetProperty("detail").GetString());
        Assert.True(preparing.LastStatusChangedAt > order.PlacedAt);                           // AC4
        Assert.Contains("Preparing", lateCancel.GetProperty("detail").GetString());            // "says why"
        Assert.Equal(OrderStatus.Delivered, delivered.Status);
    }

    private static readonly object Reason = new { reason = "Ordered by mistake" };

    [Fact]
    public async Task A_Placed_order_can_be_cancelled_once_and_an_unknown_order_is_a_404()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 100m);
        var customer = await CreateCustomerAsync();
        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        var cancelled = await ReadAsync<OrderDetailsResponse>(await PostAsync($"/api/orders/{order.Id}/cancel", Reason), HttpStatusCode.OK);

        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);                                 // US-14 AC1
        await ReadProblemAsync(await PostAsync($"/api/orders/{order.Id}/cancel", Reason), HttpStatusCode.Conflict);
        await ReadProblemAsync(await PostAsync($"/api/orders/{Guid.NewGuid()}/cancel", Reason), HttpStatusCode.NotFound);   // AC3
    }

    [Fact]
    public async Task The_cancellation_reason_and_time_are_stored_and_shown_on_the_order()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 100m);
        var customer = await CreateCustomerAsync();
        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        var cancelled = await ReadAsync<OrderDetailsResponse>(
            await PostAsync($"/api/orders/{order.Id}/cancel", new { reason = "  Restaurant is taking too long  " }), HttpStatusCode.OK);
        var fetched = await ReadAsync<OrderDetailsResponse>(await Client.GetAsync($"/api/orders/{order.Id}"), HttpStatusCode.OK);

        Assert.Equal("Restaurant is taking too long", fetched.CancellationReason);            // US-16 AC1 + AC3 (trimmed)
        Assert.NotNull(fetched.CancelledAt);                                                  // AC2
        Assert.Equal(cancelled.CancelledAt, fetched.CancelledAt);
        Assert.Equal(fetched.LastStatusChangedAt, fetched.CancelledAt);
        Assert.Null(order.CancellationReason);                                                // never cancelled: nothing shown
        Assert.Null(order.CancelledAt);
    }

    [Fact]
    public async Task Cancelling_without_a_usable_reason_is_a_400_and_the_order_stays_Placed()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 100m);
        var customer = await CreateCustomerAsync();
        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));
        var url = $"/api/orders/{order.Id}/cancel";

        var noBody = await ReadProblemAsync(await Client.PostAsync(url, content: null), HttpStatusCode.BadRequest);   // a Sprint 1 client
        var blank = await ReadProblemAsync(await PostAsync(url, new { reason = "   " }), HttpStatusCode.BadRequest);
        var tooLong = await ReadProblemAsync(await PostAsync(url, new { reason = new string('x', 251) }), HttpStatusCode.BadRequest);
        var stillPlaced = await ReadAsync<OrderDetailsResponse>(await Client.GetAsync($"/api/orders/{order.Id}"), HttpStatusCode.OK);

        Assert.True(noBody.GetProperty("errors").TryGetProperty("reason", out _));            // US-16 AC1, our usual 400 shape
        Assert.True(blank.GetProperty("errors").TryGetProperty("reason", out _));
        Assert.True(tooLong.GetProperty("errors").TryGetProperty("reason", out _));
        Assert.Equal(OrderStatus.Placed, stillPlaced.Status);
        Assert.Null(stillPlaced.CancellationReason);
    }

    [Fact]
    public async Task A_reason_of_exactly_250_characters_is_accepted()
    {
        var restaurant = await CreateRestaurantAsync();
        var dish = await CreateDishAsync(restaurant.Id, 100m);
        var customer = await CreateCustomerAsync();
        var order = await PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));
        var reason = new string('x', 250);

        var cancelled = await ReadAsync<OrderDetailsResponse>(
            await PostAsync($"/api/orders/{order.Id}/cancel", new { reason }), HttpStatusCode.OK);

        Assert.Equal(reason, cancelled.CancellationReason);                                   // the column holds the full limit
    }
}
