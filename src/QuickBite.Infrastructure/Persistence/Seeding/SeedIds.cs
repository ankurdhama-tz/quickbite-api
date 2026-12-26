namespace QuickBite.Infrastructure.Persistence.Seeding;

/// <summary>
/// Fixed Ids for the sample data, so the .http file, the demo and the integration tests can always say
/// "restaurant 10000000-...-0001". The first digit tells you the kind: 1 = restaurant, 2 = dish, 3 = customer.
/// </summary>
public static class SeedIds
{
    // Restaurants
    public static readonly Guid SpiceRoute = Guid.Parse("10000000-0000-0000-0000-000000000001");     // Pune, open
    public static readonly Guid DosaCorner = Guid.Parse("10000000-0000-0000-0000-000000000002");     // Bengaluru, open
    public static readonly Guid NightOwlCafe = Guid.Parse("10000000-0000-0000-0000-000000000003");   // Pune, CLOSED

    // Dishes: Spice Route
    public static readonly Guid PaneerTikka = Guid.Parse("20000000-0000-0000-0000-000000000001");
    public static readonly Guid DalMakhani = Guid.Parse("20000000-0000-0000-0000-000000000002");
    public static readonly Guid ButterNaan = Guid.Parse("20000000-0000-0000-0000-000000000003");
    public static readonly Guid GulabJamun = Guid.Parse("20000000-0000-0000-0000-000000000004");     // UNAVAILABLE
    public static readonly Guid SweetLassi = Guid.Parse("20000000-0000-0000-0000-000000000005");

    // Dishes: Dosa Corner
    public static readonly Guid MasalaDosa = Guid.Parse("20000000-0000-0000-0000-000000000011");
    public static readonly Guid MeduVada = Guid.Parse("20000000-0000-0000-0000-000000000012");
    public static readonly Guid FilterCoffee = Guid.Parse("20000000-0000-0000-0000-000000000013");

    // Dishes: Night Owl Cafe
    public static readonly Guid ClubSandwich = Guid.Parse("20000000-0000-0000-0000-000000000021");

    // Customers
    public static readonly Guid Asha = Guid.Parse("30000000-0000-0000-0000-000000000001");
    public static readonly Guid Rahul = Guid.Parse("30000000-0000-0000-0000-000000000002");
    public static readonly Guid Meera = Guid.Parse("30000000-0000-0000-0000-000000000003");
}
