using Libravoxen.Api.Infrastructure;

namespace Libravoxen.Api.Middleware;

public class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = CorrelationId.TryGetFromRequest(context.Request) ?? Guid.NewGuid().ToString("N");
        context.Items[CorrelationId.HttpContextItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        await next(context);
    }
}