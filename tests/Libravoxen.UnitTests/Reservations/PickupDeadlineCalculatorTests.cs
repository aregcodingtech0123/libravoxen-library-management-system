using Libravoxen.Application.Reservations;

namespace Libravoxen.UnitTests.Reservations;

public class PickupDeadlineCalculatorTests
{
    [Fact]
    public void FromReadyAtUtc_AddsFortyEightHours()
    {
        var ready = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

        var deadline = PickupDeadlineCalculator.FromReadyAtUtc(ready);

        Assert.Equal(ready.AddHours(48), deadline);
        Assert.Equal(DateTimeKind.Utc, deadline.Kind);
    }
}
