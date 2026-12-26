using QuickBite.Application.Common.Paging;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Application.Restaurants;

// ---------- Requests (what comes in) ----------

/// <summary>US-01. Strings are nullable on purpose: a missing field must reach the validator and become a 400.</summary>
public sealed record CreateRestaurantRequest(string? Name, string? City);

/// <summary>
/// US-04. <c>bool?</c>, not <c>bool</c>: with a plain bool, a body of <c>{}</c> would silently mean "close it".
/// </summary>
public sealed record SetRestaurantStatusRequest(bool? IsOpen);

/// <summary>US-02 query string: ?city=Pune&amp;isOpen=true&amp;sortBy=joined&amp;sortDirection=desc&amp;page=1&amp;pageSize=20</summary>
public sealed record RestaurantListQuery : IPagedQuery
{
    public string? City { get; init; }
    public bool? IsOpen { get; init; }
    public string? SortBy { get; init; }            // name (default) | joined
    public string? SortDirection { get; init; }     // asc (default) | desc
    public int Page { get; init; } = PagingLimits.DefaultPage;
    public int PageSize { get; init; } = PagingLimits.DefaultPageSize;
}

/// <summary>D12: the whitelist of sort fields for restaurants.</summary>
public static class RestaurantSortFields
{
    public const string Name = "name";
    public const string Joined = "joined";
    public static readonly IReadOnlyList<string> All = [Name, Joined];
}

// ---------- Responses (what goes out) ----------

public sealed record RestaurantResponse(Guid Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt);

/// <summary>US-03 AC1: the details view adds how many dishes are currently available.</summary>
public sealed record RestaurantDetailsResponse(
    Guid Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt, int AvailableDishCount);

internal static class RestaurantMappings
{
    // Entities never leave the Application layer: controllers only ever see these records.
    public static RestaurantResponse ToResponse(this Restaurant r) => new(r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt);

    public static RestaurantDetailsResponse ToDetailsResponse(this Restaurant r, int availableDishCount) =>
        new(r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, availableDishCount);
}
