using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickBite.Application.Customers;
using QuickBite.Application.Dishes;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Dishes;

namespace QuickBite.IntegrationTests.Infrastructure;

/// <summary>
/// Shared helpers. Every test creates its OWN restaurants, dishes and customers with unique names, so tests never
/// depend on each other or on the order they run in. The seed data is only read, never changed.
/// </summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(QuickBiteApiFactory factory)
{
    // Same JSON rules as the API: camelCase names and enums as text.
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected QuickBiteApiFactory Factory { get; } = factory;

    // A real HttpClient whose requests go straight into the in-memory server (no network port).
    protected HttpClient Client { get; } = factory.CreateClient();

    protected static string Unique(string name) => $"{name} {Guid.NewGuid().ToString()[..8]}";

    protected Task<HttpResponseMessage> PostAsync(string url, object? body) => Client.PostAsJsonAsync(url, body, Json);

    protected Task<HttpResponseMessage> PutAsync(string url, object body) => Client.PutAsJsonAsync(url, body, Json);

    protected Task<HttpResponseMessage> PatchAsync(string url, object body) =>
        Client.PatchAsync(url, JsonContent.Create(body, options: Json));

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }

    /// <summary>Asserts the status and the ProblemDetails shape, and returns the parsed body for further checks.</summary>
    protected static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonDocument.Parse(text).RootElement;
        Assert.Equal((int)expected, body.GetProperty("status").GetInt32());
        return body;
    }

    // ---------- Arrange helpers that go through the real API ----------

    protected async Task<RestaurantResponse> CreateRestaurantAsync(bool open = true, string city = "Pune")
    {
        var restaurant = await ReadAsync<RestaurantResponse>(
            await PostAsync("/api/restaurants", new { name = Unique("Restaurant"), city }), HttpStatusCode.Created);

        if (open)
            restaurant = await ReadAsync<RestaurantResponse>(
                await PatchAsync($"/api/restaurants/{restaurant.Id}/status", new { isOpen = true }), HttpStatusCode.OK);

        return restaurant;
    }

    protected async Task<DishResponse> CreateDishAsync(
        Guid restaurantId, decimal price, string? name = null, DishCategory category = DishCategory.MainCourse) =>
        await ReadAsync<DishResponse>(
            await PostAsync($"/api/restaurants/{restaurantId}/dishes", new { name = name ?? Unique("Dish"), price, category }),
            HttpStatusCode.Created);

    protected async Task<CustomerResponse> CreateCustomerAsync() =>
        await ReadAsync<CustomerResponse>(
            await PostAsync("/api/customers", new
            {
                fullName = "Test Customer",
                email = $"{Guid.NewGuid():N}@example.com",
                phone = "9876543210"
            }),
            HttpStatusCode.Created);
}
