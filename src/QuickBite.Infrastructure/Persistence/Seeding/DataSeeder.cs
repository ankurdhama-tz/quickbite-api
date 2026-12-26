using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Seeding;

/// <summary>
/// Fills an empty database with sample restaurants, dishes and customers (the fresh-clone rule).
/// Everything is built through the Domain's own Create methods, so sample data obeys every business rule.
/// Running it again does nothing.
/// </summary>
internal sealed class DataSeeder(QuickBiteDbContext db, TimeProvider clock, ILogger<DataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        // Idempotent: if anything is already there, this is not a fresh database. Leave it alone.
        if (await db.Restaurants.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Database already has data; skipping seeding");
            return;
        }

        var now = clock.GetUtcNow();   // UTC: Npgsql only writes DateTimeOffset values with offset 0 to timestamptz

        // Restaurants: two open, one closed (to demonstrate US-10 AC5, "restaurant is closed").
        var spiceRoute = WithId(Restaurant.Create("Spice Route", "Pune", now), SeedIds.SpiceRoute);
        var dosaCorner = WithId(Restaurant.Create("Dosa Corner", "Bengaluru", now), SeedIds.DosaCorner);
        var nightOwl = WithId(Restaurant.Create("Night Owl Cafe", "Pune", now), SeedIds.NightOwlCafe);
        spiceRoute.Open();
        dosaCorner.Open();

        Dish[] dishes =
        [
            WithId(Dish.Create(spiceRoute.Id, "Paneer Tikka", "Chargrilled cottage cheese with peppers", 280.00m, DishCategory.Starter, isVegetarian: true), SeedIds.PaneerTikka),
            WithId(Dish.Create(spiceRoute.Id, "Dal Makhani", "Slow-cooked black lentils with butter", 240.00m, DishCategory.MainCourse, isVegetarian: true), SeedIds.DalMakhani),
            WithId(Dish.Create(spiceRoute.Id, "Butter Naan", null, 60.00m, DishCategory.MainCourse, isVegetarian: true), SeedIds.ButterNaan),
            WithId(Dish.Create(spiceRoute.Id, "Gulab Jamun", "Two pieces, served warm", 90.00m, DishCategory.Dessert, isVegetarian: true), SeedIds.GulabJamun),
            WithId(Dish.Create(spiceRoute.Id, "Sweet Lassi", null, 80.00m, DishCategory.Beverage, isVegetarian: true), SeedIds.SweetLassi),

            WithId(Dish.Create(dosaCorner.Id, "Masala Dosa", "Crisp dosa with potato filling", 150.00m, DishCategory.MainCourse, isVegetarian: true), SeedIds.MasalaDosa),
            WithId(Dish.Create(dosaCorner.Id, "Medu Vada", "Two vadas with sambar and chutney", 90.00m, DishCategory.Starter, isVegetarian: true), SeedIds.MeduVada),
            WithId(Dish.Create(dosaCorner.Id, "Filter Coffee", null, 40.00m, DishCategory.Beverage, isVegetarian: true), SeedIds.FilterCoffee),

            WithId(Dish.Create(nightOwl.Id, "Club Sandwich", null, 220.00m, DishCategory.MainCourse), SeedIds.ClubSandwich)
        ];

        // One unavailable dish, to demonstrate US-07 and US-10 AC6.
        dishes.Single(d => d.Id == SeedIds.GulabJamun).MarkUnavailable();

        Customer[] customers =
        [
            WithId(Customer.Create("Asha Rao", "asha.rao@example.com", "9876543210", now), SeedIds.Asha),
            WithId(Customer.Create("Rahul Verma", "rahul.verma@example.com", "9123456780", now), SeedIds.Rahul),
            WithId(Customer.Create("Meera Iyer", "meera.iyer@example.com", "9988776655", now), SeedIds.Meera)
        ];

        db.Restaurants.AddRange(spiceRoute, dosaCorner, nightOwl);
        db.Dishes.AddRange(dishes);
        db.Customers.AddRange(customers);
        await db.SaveChangesAsync(cancellationToken);   // one transaction: all of it, or none of it

        logger.LogInformation(
            "Seeded {RestaurantCount} restaurants, {DishCount} dishes and {CustomerCount} customers",
            3, dishes.Length, customers.Length);
    }

    /// <summary>
    /// Replaces the random Guid v7 from Create with a fixed one. The Domain has no public way to choose an Id
    /// (and shouldn't); EF Core can write the protected setter, and only seeding needs this.
    /// </summary>
    private T WithId<T>(T entity, Guid id) where T : Entity
    {
        db.Entry(entity).Property(e => e.Id).CurrentValue = id;
        return entity;
    }
}
