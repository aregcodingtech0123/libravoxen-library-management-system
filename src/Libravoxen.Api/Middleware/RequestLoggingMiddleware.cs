using System.Diagnostics;
using Libravoxen.Api.Infrastructure;

namespace Libravoxen.Api.Middleware;

public class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await next(context);
        }
        finally
        {
            stopwatch.Stop();
            var correlationId = CorrelationId.Get(context) ?? CorrelationId.GetOrCreate(context);
            var statusCode = context.Response.StatusCode;
            var method = context.Request.Method;
            var path = context.Request.Path.Value ?? string.Empty;
            var durationMs = stopwatch.ElapsedMilliseconds;

            using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
            {
                if (statusCode >= StatusCodes.Status500InternalServerError)
                {
                    logger.LogError(
                        "HTTP {Method} {Path} responded {StatusCode} in {DurationMs} ms",
                        method, path, statusCode, durationMs);
                }
                else if (statusCode >= StatusCodes.Status400BadRequest)
                {
                    logger.LogWarning(
                        "HTTP {Method} {Path} responded {StatusCode} in {DurationMs} ms",
                        method, path, statusCode, durationMs);
                }
                else
                {
                    logger.LogInformation(
                        "HTTP {Method} {Path} responded {StatusCode} in {DurationMs} ms",
                        method, path, statusCode, durationMs);
                }
            }
        }
    }
}