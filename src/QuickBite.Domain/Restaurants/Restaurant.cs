using QuickBite.Domain.Common;

namespace QuickBite.Domain.Restaurants;

public class Restaurant : Entity
{
    public string Name { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;
    public bool IsOpen { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    // Only for EF Core, which needs to build an empty object and then fill it from a database row.
    private Restaurant()
    {
    }

    public static Restaurant Create(string name, string city, DateTimeOffset now)
    {
        return new Restaurant
        {
            Id = Guid.CreateVersion7(),
            Name = Guard.RequiredText(name, DomainLimits.RestaurantNameMaxLength, nameof(name)),
            City = Guard.RequiredText(city, DomainLimits.CityMaxLength, nameof(city)),
            IsOpen = false,          // US-01 AC2: a new restaurant starts closed
            JoinedAt = now
        };
    }

    public void Open() => IsOpen = true;

    public void Close() => IsOpen = false;
}
