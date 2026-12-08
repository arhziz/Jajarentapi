using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JajaRent.Api.Hosting;

public sealed class Errors(IProblemDetailsService problems, ILogger<Errors> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken ct
    )
    {
        var (status, title) = exception switch
        {
            ApiException e => (e.Status, e.Message),
            RuleException e => (400, e.Message),
            DbUpdateConcurrencyException => (409, "The resource changed. Reload and retry."),
            DbUpdateException => (
                409,
                "The write conflicts with an existing record or constraint."
            ),
            System.Text.Json.JsonException => (400, "Invalid JSON payload."),
            BadHttpRequestException e => (e.StatusCode, "Invalid request."),
            _ => (500, "An unexpected error occurred."),
        };
        if (status >= 500)
            logger.LogError(
                "Request failed with {ErrorType}; correlation {CorrelationId}",
                exception.GetType().Name,
                context.TraceIdentifier
            );
        context.Response.StatusCode = status;
        await problems.WriteAsync(
            new()
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = status,
                    Title = title,
                    Extensions = { ["traceId"] = context.TraceIdentifier },
                },
            }
        );
        return true;
    }
}
