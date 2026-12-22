using Libravoxen.Api.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Libravoxen.UnitTests.Api;

public class CorrelationIdTests
{
    [Fact]
    public void TryGetFromRequest_WhenMissing_ReturnsNull()
    {
        var context = new DefaultHttpContext();
        Assert.Null(CorrelationId.TryGetFromRequest(context.Request));
    }

    [Theory]
    [InlineData("abc-123_45.test")]
    [InlineData("ABCDEFghijklmnop")]
    public void TryGetFromRequest_WhenValid_ReturnsValue(string value)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationId.HeaderName] = value;
        Assert.Equal(value, CorrelationId.TryGetFromRequest(context.Request));
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("bad/slash")]
    [InlineData("unicode—dash")]
    public void TryGetFromRequest_WhenInvalidCharacters_ReturnsNull(string value)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationId.HeaderName] = value;
        Assert.Null(CorrelationId.TryGetFromRequest(context.Request));
    }

    [Fact]
    public void TryGetFromRequest_WhenTooLong_ReturnsNull()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationId.HeaderName] = new string('a', CorrelationId.MaxLength + 1);
        Assert.Null(CorrelationId.TryGetFromRequest(context.Request));
    }

    [Fact]
    public void GetOrCreate_WhenNotSet_GeneratesId()
    {
        var context = new DefaultHttpContext();
        var id = CorrelationId.GetOrCreate(context);
        Assert.False(string.IsNullOrEmpty(id));
        Assert.Equal(id, CorrelationId.Get(context));
    }
}