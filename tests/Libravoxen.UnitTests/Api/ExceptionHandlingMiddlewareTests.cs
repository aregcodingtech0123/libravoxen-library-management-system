using System.Text.Json;
using Libravoxen.Api.Infrastructure;
using Libravoxen.Api.Middleware;
using Libravoxen.Application.Common.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Libravoxen.UnitTests.Api;

public class ExceptionHandlingMiddlewareTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Theory]
    [InlineData(typeof(NotFoundException), StatusCodes.Status404NotFound, "missing")]
    [InlineData(typeof(ConflictException), StatusCodes.Status409Conflict, "conflict")]
    [InlineData(typeof(ValidationException), StatusCodes.Status400BadRequest, "invalid")]
    [InlineData(typeof(TransientPersistenceException), StatusCodes.Status503ServiceUnavailable, "busy")]
    public async Task InvokeAsync_KnownApplicationException_ReturnsProblemDetails(
        Type exceptionType,
        int expectedStatus,
        string message)
    {
        var ex = (Exception)Activator.CreateInstance(exceptionType, message)!;
        var context = CreateContext();
        context.Items[CorrelationId.HttpContextItemKey] = "trace-xyz";
        var middleware = new ExceptionHandlingMiddleware(_ => throw ex, NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        var body = await ReadBody(context);
        Assert.Equal(expectedStatus, body.GetProperty("status").GetInt32());
        if (exceptionType == typeof(ValidationException))
        {
            Assert.True(body.TryGetProperty("errors", out _));
        }
        else
        {
            Assert.Equal(message, body.GetProperty("detail").GetString());
        }

        Assert.Equal("trace-xyz", body.GetProperty("traceId").GetString());
        Assert.False(body.TryGetProperty("stackTrace", out _));
    }

    [Fact]
    public async Task InvokeAsync_ValidationException_IncludesErrorsDictionary()
    {
        var context = CreateContext();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new ValidationException("bad field"),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        var body = await ReadBody(context);
        Assert.True(body.TryGetProperty("errors", out var errors));
        Assert.True(errors.EnumerateObject().Any());
    }

    [Fact]
    public async Task InvokeAsync_UnexpectedException_ReturnsSafeGeneric500()
    {
        var context = CreateContext();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("SQLite Error: secret connection string=foo"),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        var body = await ReadBody(context);
        var detail = body.GetProperty("detail").GetString();
        Assert.Equal(ApiProblemDetails.GenericServerErrorDetail, detail);
        Assert.DoesNotContain("SQLite", detail, StringComparison.Ordinal);
        Assert.DoesNotContain("connection string", detail, StringComparison.OrdinalIgnoreCase);
        var json = context.Response.Body is MemoryStream ms ? System.Text.Encoding.UTF8.GetString(ms.ToArray()) : "";
        Assert.DoesNotContain("InvalidOperationException", json, StringComparison.Ordinal);
        Assert.DoesNotContain("stackTrace", json, StringComparison.OrdinalIgnoreCase);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/books";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<JsonElement> ReadBody(HttpContext context)
    {
        context.Response.Body.Position = 0;
        return await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body, JsonOptions);
    }
}