using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace QuickBite.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the REAL API in memory (WebApplicationFactory) against a REAL, throwaway PostgreSQL in Docker
/// (Testcontainers). Nothing is faked: routing, validation, EF Core, SQL, migrations and seeding all run for real.
/// One instance is shared by every test class in the "api" collection, so the container starts only once.
/// </summary>
public sealed class QuickBiteApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same major version as docker-compose.yml, so tests run against the same database engine as development.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    /// <summary>Counts SQL commands, so tests can prove "one query, not one per dish" (US-11 AC3).</summary>
    public SqlCommandCounter SqlCommands { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Program.cs reads the connection string while the app is being built. An environment variable is read at
        // that moment and overrides appsettings.Development.json ("__" means one level deeper: ConnectionStrings:QuickBite).
        Environment.SetEnvironmentVariable("ConnectionStrings__QuickBite", _postgres.GetConnectionString());

        // Touching Services builds and starts the app. In the Development environment (the factory's default) that
        // applies the migrations and seeds the sample data: the fresh-clone path, tested on every run.
        _ = Services;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
            services.ConfigureDbContext<QuickBiteDbContext>(options => options.AddInterceptors(SqlCommands)));
    }

    public new async Task DisposeAsync()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__QuickBite", null);
        await base.DisposeAsync();
        await _postgres.DisposeAsync();   // the container and its data are thrown away
    }
}

/// <summary>Every test class that talks to the API joins this collection and shares one factory.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<QuickBiteApiFactory>
{
    public const string Name = "api";
}
