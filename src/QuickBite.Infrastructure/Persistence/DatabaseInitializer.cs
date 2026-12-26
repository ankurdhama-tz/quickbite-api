using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Infrastructure.Persistence.Seeding;

namespace QuickBite.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Brings the database up to date (applies any pending migrations), then seeds it if it is empty.
    /// Called once at startup, so a fresh clone works with no manual "dotnet ef database update".
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        // The DbContext is scoped (one per request). At startup there is no request, so we make a scope ourselves
        // and dispose it when done.
        await using var scope = services.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
        await db.Database.MigrateAsync(cancellationToken);   // upgrades, never recreates (D10)

        var seeder = scope.ServiceProvider.GetRequiredService<DataSeeder>();
        await seeder.SeedAsync(cancellationToken);
    }
}
