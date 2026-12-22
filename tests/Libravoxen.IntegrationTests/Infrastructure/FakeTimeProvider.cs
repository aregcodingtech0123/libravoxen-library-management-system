namespace Libravoxen.IntegrationTests.Infrastructure;

public sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}