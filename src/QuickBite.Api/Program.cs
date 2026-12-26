using QuickBite.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Fail at startup, loudly, if the connection string is missing (not later on the first request).
var connectionString = builder.Configuration.GetConnectionString("QuickBite")
    ?? throw new InvalidOperationException("Connection string 'QuickBite' is not configured.");
builder.Services.AddInfrastructure(connectionString);

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
