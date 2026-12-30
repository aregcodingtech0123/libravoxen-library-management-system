namespace Libravoxen.IntegrationTests.Infrastructure;

public sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public DateTimeOffset UtcNow { get; private set; } = utcNow;

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public void SetUtcNow(DateTimeOffset value) => UtcNow = value;
}