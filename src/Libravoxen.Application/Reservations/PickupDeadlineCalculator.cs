namespace Libravoxen.Application.Reservations;

public static class PickupDeadlineCalculator
{
    public static readonly TimeSpan PickupWindow = TimeSpan.FromHours(48);

    public static DateTime FromReadyAtUtc(DateTime readyAtUtc) =>
        DateTime.SpecifyKind(readyAtUtc, DateTimeKind.Utc).Add(PickupWindow);
}
