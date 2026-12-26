using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Api.ErrorHandling;
using QuickBite.Domain.Common;

namespace QuickBite.UnitTests.Api;

public class GlobalExceptionHandlerTests
{
    // Runs the real handler with the real ProblemDetails writer against a fake HTTP request, then reads the JSON.
    private static async Task<(int Status, string ContentType, JsonElement Body)> Handle(Exception exception)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "POST";
        context.Request.Path = "/api/orders";
        context.Response.Body = new MemoryStream();

        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.True(handled);

        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, context.Response.ContentType ?? "", json.RootElement.Clone());
    }

    public static TheoryData<Exception, int> Mappings => new()
    {
        { new NotFoundException("Restaurant 123 was not found."), 404 },
        { new ConflictException("Cannot move the order from Placed to Delivered."), 409 },
        { new BusinessRuleException("Restaurant 'Night Owl Cafe' is closed."), 422 }
    };

    [Theory]
    [MemberData(nameof(Mappings))]
    public async Task Domain_exceptions_map_to_their_status_with_the_message(Exception exception, int expectedStatus)
    {
        var (status, contentType, body) = await Handle(exception);

        Assert.Equal(expectedStatus, status);
        Assert.StartsWith("application/problem+json", contentType);
        Assert.Equal(expectedStatus, body.GetProperty("status").GetInt32());
        Assert.Equal(exception.Message, body.GetProperty("detail").GetString());
        Assert.Equal("POST /api/orders", body.GetProperty("instance").GetString());
        Assert.True(body.TryGetProperty("type", out _));       // filled in by the ProblemDetails service
        Assert.True(body.TryGetProperty("traceId", out _));    // lets support find the matching log entry
    }

    [Fact]
    public async Task A_validation_failure_is_a_400_with_errors_per_field()
    {
        var exception = new FluentValidation.ValidationException(
        [
            new FluentValidation.Results.ValidationFailure("PageSize", "'Page Size' must be between 1 and 100."),
            new FluentValidation.Results.ValidationFailure("SortBy", "'Sort By' must be one of: name, joined."),
            new FluentValidation.Results.ValidationFailure("SortBy", "Second message for the same field.")
        ]);

        var (status, _, body) = await Handle(exception);

        Assert.Equal(400, status);
        var errors = body.GetProperty("errors");
        Assert.Equal(1, errors.GetProperty("pageSize").GetArrayLength());     // camelCase, like the JSON fields
        Assert.Equal(2, errors.GetProperty("sortBy").GetArrayLength());       // grouped by field
    }

    [Fact]
    public async Task Nested_field_names_are_camelCased_in_every_segment()
    {
        var exception = new FluentValidation.ValidationException(
            [new FluentValidation.Results.ValidationFailure("Items[1].Quantity", "'Quantity' must be between 1 and 10.")]);

        var (_, _, body) = await Handle(exception);

        Assert.True(body.GetProperty("errors").TryGetProperty("items[1].quantity", out _));
    }

    [Fact]
    public async Task Business_rule_details_are_listed_as_problems()
    {
        var exception = new BusinessRuleException("Some dishes cannot be ordered.",
            ["'Gulab Jamun' is currently unavailable.", "'Masala Dosa' belongs to a different restaurant."]);

        var (_, _, body) = await Handle(exception);

        var problems = body.GetProperty("problems").EnumerateArray().Select(p => p.GetString()!).ToList();
        Assert.Equal(exception.Details, problems);
    }

    [Fact]
    public async Task A_business_rule_without_details_has_no_problems_field()
    {
        var (_, _, body) = await Handle(new BusinessRuleException("Restaurant is closed."));

        Assert.False(body.TryGetProperty("problems", out _));
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(ArgumentException))]          // a Guard firing = a bug, not a user mistake
    public async Task Anything_else_is_a_500_that_hides_the_internal_message(Type exceptionType)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType, "Secret connection string: Password=xyz")!;

        var (status, _, body) = await Handle(exception);

        Assert.Equal(500, status);
        var detail = body.GetProperty("detail").GetString();
        Assert.DoesNotContain("Password", detail);
    }
}
