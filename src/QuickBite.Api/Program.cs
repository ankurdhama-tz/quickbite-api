using QuickBite.Infrastructure;
using QuickBite.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Fail at startup, loudly, if the connection string is missing (not later on the first request).
var connectionString = builder.Configuration.GetConnectionString("QuickBite")
    ?? throw new InvalidOperationException("Connection string 'QuickBite' is not configured.");
builder.Services.AddInfrastructure(connectionString);

// One clock for the whole app (D11). Code asks for TimeProvider; tests can swap in a fake one.
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Fresh-clone rule: apply migrations and seed sample data on startup, in Development only.
    // Production databases are upgraded deliberately (a reviewed script), never as a side effect of starting the app.
    await app.Services.InitializeDatabaseAsync();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
