using System.Text.Json.Serialization;
using QuickBite.Api.ErrorHandling;
using QuickBite.Application;
using QuickBite.Application.Orders;
using QuickBite.Infrastructure;
using QuickBite.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Fail at startup, loudly, if the connection string is missing (not later on the first request).
var connectionString = builder.Configuration.GetConnectionString("QuickBite")
    ?? throw new InvalidOperationException("Connection string 'QuickBite' is not configured.");
builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);

// D7: delivery fee rules from the "DeliveryFee" configuration section. Checked once at startup, so a typo
// like a negative fee stops the app immediately instead of producing wrong bills later.
builder.Services.AddOptions<DeliveryFeeOptions>()
    .Bind(builder.Configuration.GetSection(DeliveryFeeOptions.SectionName))
    .Validate(o => o.Fee >= 0 && o.FreeDeliveryThreshold >= 0, "DeliveryFee values cannot be negative.")
    .ValidateOnStart();

// One clock for the whole app (D11). Code asks for TimeProvider; tests can swap in a fake one.
builder.Services.AddSingleton(TimeProvider.System);

// Errors: every failure becomes RFC 9457 ProblemDetails JSON, from one handler (no try/catch in controllers).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Enums travel as text in JSON ("MainCourse", not 2): readable, and reordering the enum can't break clients.
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // Unreadable JSON (e.g. "category": "Pizza") still gets a 400, but without the raw parser message,
        // which names our internal C# types.
        o.AllowInputFormatterExceptionMessages = false;
    });
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// First in the pipeline, so it catches exceptions thrown by everything after it.
app.UseExceptionHandler();
// Empty error responses (e.g. 404 for an unknown URL, 405 wrong verb) also get a ProblemDetails body.
app.UseStatusCodePages();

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

// Top-level statements compile into an internal Program class; this makes it public so the integration tests
// can start the real app with WebApplicationFactory<Program>.
public partial class Program;
