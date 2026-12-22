using Libravoxen.Api.Infrastructure;
using Libravoxen.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Libravoxen.UnitTests.Api;

public class RequestLoggingMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_LogsStructuredFields()
    {
        var collector = new LogCollector();
        var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(collector));
        var logger = loggerFactory.CreateLogger<RequestLoggingMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/books";
        context.Items[CorrelationId.HttpContextItemKey] = "corr-log-1";
        context.Response.StatusCode = StatusCodes.Status200OK;

        var middleware = new RequestLoggingMiddleware(_ =>
        {
            context.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        }, logger);

        await middleware.InvokeAsync(context);

        var entry = Assert.Single(collector.Entries);
        Assert.Equal("corr-log-1", collector.Scope.GetValueOrDefault("CorrelationId")?.ToString());
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("GET", entry.StateValues.GetValueOrDefault("Method")?.ToString());
        Assert.Equal("/api/books", entry.StateValues.GetValueOrDefault("Path")?.ToString());
        Assert.Equal(200, entry.StateValues.GetValueOrDefault("StatusCode"));
    }

    private sealed class LogCollector : ILoggerProvider
    {
        public List<LogEntry> Entries { get; } = [];
        public Dictionary<string, object?> Scope { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CollectorLogger(Entries, Scope);

        public void Dispose() { }

        private sealed class CollectorLogger(List<LogEntry> entries, Dictionary<string, object?> scope) : ILogger
        {
            public IDisposable BeginScope<TState>(TState state) where TState : notnull
            {
                if (state is IEnumerable<KeyValuePair<string, object?>> kvps)
                {
                    foreach (var kv in kvps)
                        scope[kv.Key] = kv.Value;
                }

                return NullScope.Instance;
            }

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var values = new Dictionary<string, object?>();
                if (state is IEnumerable<KeyValuePair<string, object?>> kvps)
                {
                    foreach (var kv in kvps)
                        values[kv.Key] = kv.Value;
                }

                entries.Add(new LogEntry(logLevel, values, formatter(state, exception)));
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();
            public void Dispose() { }
        }
    }

    private sealed record LogEntry(LogLevel Level, Dictionary<string, object?> StateValues, string Message);
}