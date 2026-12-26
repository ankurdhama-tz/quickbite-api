using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuickBite.Domain.Common;

namespace QuickBite.Api.ErrorHandling;

/// <summary>
/// The one place where exceptions become HTTP responses. Controllers never catch anything.
/// A failed request validator maps to 400 with per-field errors (D5).
/// Expected business outcomes (DomainException children) map to 404 / 409 / 422 with their message;
/// anything else is a bug: 500, logged with the full exception, and no internal details sent to the client.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "One or more validation errors occurred"),
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict with the current state"),
            BusinessRuleException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            // The exception object goes first, so the stack trace is recorded. Template, not interpolation.
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            // Expected outcomes are not errors in our system: a Warning is enough, and no stack trace.
            logger.LogWarning("Request {Method} {Path} rejected with {StatusCode}: {Reason}",
                httpContext.Request.Method, httpContext.Request.Path, statusCode, exception.Message);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            // Domain messages are written for the client. A bug's message may expose internals, so never send it.
            Detail = exception switch
            {
                ValidationException => "See the errors for details.",
                DomainException => exception.Message,
                _ => "Please try again later."
            },
            Instance = $"{httpContext.Request.Method} {httpContext.Request.Path}"
        };

        // Same "errors" shape ASP.NET Core uses for its own model-binding 400s: { "fieldName": ["message", ...] }.
        if (exception is ValidationException validation)
            problem.Extensions["errors"] = validation.Errors
                .GroupBy(e => ToJsonPath(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

        // US-10 AC6: "the response names the problem dishes".
        if (exception is BusinessRuleException { Details.Count: > 0 } businessRule)
            problem.Extensions["problems"] = businessRule.Details;

        httpContext.Response.StatusCode = statusCode;

        // The ProblemDetails service fills in "type" (a link to the HTTP spec for this status) and "traceId",
        // and writes application/problem+json. Returning true tells ASP.NET Core the exception is handled.
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    // "Items[1].Quantity" -> "items[1].quantity": camelCase every segment, so error keys match the JSON the client sent.
    private static string ToJsonPath(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
