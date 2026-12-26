using QuickBite.Application.Common.Paging;
using QuickBite.Domain.Dishes;

namespace QuickBite.Application.Dishes;

// ---------- Requests ----------

/// <summary>
/// US-05 (add) and US-06 (edit) use the same body, because US-06 AC1 says the same rules apply.
/// Everything is nullable so that a missing field reaches the validator and becomes a clear 400.
/// IsVegetarian (US-15, Sprint 2) is optional and means "not vegetarian" when left out, so clients written for
/// Sprint 1 keep working unchanged after the upgrade.
/// </summary>
public sealed record SaveDishRequest(
    string? Name, string? Description, decimal? Price, DishCategory? Category, bool? IsVegetarian = null);

/// <summary>US-07. <c>bool?</c> so that <c>{}</c> is a 400, not a silent "unavailable".</summary>
public sealed record SetDishAvailabilityRequest(bool? IsAvailable);

/// <summary>US-08 query string: ?category=Starter&amp;maxPrice=300&amp;availableOnly=true&amp;sortBy=price&amp;sortDirection=asc</summary>
public sealed record MenuQuery : IPagedQuery
{
    public DishCategory? Category { get; init; }
    public decimal? MaxPrice { get; init; }
    public bool? AvailableOnly { get; init; }
    public bool? VegetarianOnly { get; init; }      // US-15 AC3
    public string? SortBy { get; init; }            // name (default) | price
    public string? SortDirection { get; init; }     // asc (default) | desc
    public int Page { get; init; } = PagingLimits.DefaultPage;
    public int PageSize { get; init; } = PagingLimits.DefaultPageSize;
}

/// <summary>D12: the whitelist of sort fields for a menu.</summary>
public static class MenuSortFields
{
    public const string Name = "name";
    public const string Price = "price";
    public static readonly IReadOnlyList<string> All = [Name, Price];
}

// ---------- Responses ----------

public sealed record DishResponse(
    Guid Id, Guid RestaurantId, string Name, string? Description, decimal Price, DishCategory Category, bool IsAvailable,
    bool IsVegetarian);

internal static class DishMappings
{
    public static DishResponse ToResponse(this Dish d) =>
        new(d.Id, d.RestaurantId, d.Name, d.Description, d.Price, d.Category, d.IsAvailable, d.IsVegetarian);
}
