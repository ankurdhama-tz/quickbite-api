using Microsoft.EntityFrameworkCore;
using Npgsql;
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

    /// <summary>
    /// Every save goes through here (SaveChangesAsync(token) calls this overload). A unique-index violation from
    /// PostgreSQL becomes a ConflictException (409), so the race "two sign-ups with the same email at the same
    /// moment" ends with a clean 409 for the loser instead of a 500 (D6, layer 2).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            throw new ConflictException(UniqueViolationMessage(pg.ConstraintName), ex);
        }
    }

    // Index names come from the entity configurations (EF names them IX_<Table>_<Column>).
    private static string UniqueViolationMessage(string? constraintName) => constraintName switch
    {
        "IX_Customers_Email" => "A customer with this email is already registered.",
        _ => "A record with the same unique value already exists."
    };
}
