using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Application.Common.Persistence;
using QuickBite.Application.Customers;
using QuickBite.Application.Dishes;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Infrastructure.Persistence;
using QuickBite.Infrastructure.Persistence.Repositories;
using QuickBite.Infrastructure.Persistence.Seeding;

namespace QuickBite.Infrastructure;

/// <summary>
/// Everything the Infrastructure layer registers, behind one call. Program.cs only says
/// builder.Services.AddInfrastructure(...) and never needs to know about EF Core or Npgsql.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<QuickBiteDbContext>(options => options.UseNpgsql(connectionString));
        // Same instance as the DbContext in this request, so repositories and the unit of work share one change tracker.
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<QuickBiteDbContext>());
        services.AddScoped<IRestaurantRepository, RestaurantRepository>();
        services.AddScoped<IDishRepository, DishRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<DataSeeder>();

        return services;
    }
}
