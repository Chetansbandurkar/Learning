using ECommerce.Application.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.ExceptionHandling;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            exception,
            "An exception occurred: {Message}",
            exception.Message);

        if (exception is ConcurrencyException)
        {
            return await WriteProblemDetailsAsync(httpContext, 409, "Concurrency conflict", exception.Message, cancellationToken);
        }

        if (exception is KeyNotFoundException)
        {
            return await WriteProblemDetailsAsync(httpContext, 404, "Resource not found", exception.Message, cancellationToken);
        }

        if (exception is UnauthorizedAccessException)
        {
            return await WriteProblemDetailsAsync(httpContext, 401, "Unauthorized", exception.Message, cancellationToken);
        }

        if (exception is InvalidOperationException)
        {
            return await WriteProblemDetailsAsync(httpContext, 400, "Invalid operation", exception.Message, cancellationToken);
        }

        return await WriteProblemDetailsAsync(httpContext, 500, "An unexpected error occurred", "The server could not complete the request.", cancellationToken);
    }

    private static async ValueTask<bool> WriteProblemDetailsAsync(
        HttpContext context,
        int statusCode,
        string title,
        string detail,
        CancellationToken cancellationToken)
    {
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        }, cancellationToken);
        return true;
    }
}