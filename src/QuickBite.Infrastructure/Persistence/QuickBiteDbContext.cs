using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common.Persistence;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// EF Core's view of the database: one DbSet per table we query directly. The table and column rules live in
/// the Configurations folder, one class per entity, so this file stays short.
/// It is also the unit of work: DbContext already has exactly the SaveChangesAsync that IUnitOfWork asks for.
/// </summary>
public class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Finds every IEntityTypeConfiguration<T> class in this project and applies it.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);

        // Our Ids are created in code (Guid v7), never by the database. Telling EF "never generated" matters:
        // otherwise a new OrderItem with an Id already set could be mistaken for an existing row to UPDATE.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
        {
            modelBuilder.Entity(entityType.ClrType)
                .Property(nameof(Entity.Id))
                .ValueGeneratedNever();
        }
    }
}
