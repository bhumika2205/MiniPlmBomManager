using System.Net;
using System.Text.Json;
using MiniPlm.Api.Domain;

namespace MiniPlm.Api.Middleware;

/// <summary>
/// Converts domain exceptions and unhandled errors into clean RFC-style JSON error payloads
/// without leaking raw stack traces to API clients.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (CycleDetectedException ex)
        {
            await WriteJsonErrorAsync(context, ex.StatusCode, "CYCLE_DETECTED", ex.Message, ex.CyclePath);
        }
        catch (DomainException ex)
        {
            await WriteJsonErrorAsync(context, ex.StatusCode, "DOMAIN_RULE_VIOLATION", ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception processing {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await WriteJsonErrorAsync(
                context,
                (int)HttpStatusCode.InternalServerError,
                "INTERNAL_ERROR",
                "An unexpected server error occurred. Please check server logs.");
        }
    }

    private static Task WriteJsonErrorAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message,
        object? details = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var payload = new
        {
            error = code,
            message,
            status = statusCode,
            details,
            timestampUtc = DateTime.UtcNow
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}
