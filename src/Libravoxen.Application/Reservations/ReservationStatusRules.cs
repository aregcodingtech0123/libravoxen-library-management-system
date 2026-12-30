using Libravoxen.Domain.Reservations;

namespace Libravoxen.Application.Reservations;

public static class ReservationStatusRules
{
    public static bool IsActive(ReservationStatus status) =>
        status is ReservationStatus.Pending or ReservationStatus.ReadyForPickup;

    public static bool IsTerminal(ReservationStatus status) =>
        status is ReservationStatus.Completed or ReservationStatus.Cancelled or ReservationStatus.Expired;

    public static bool CanTransition(ReservationStatus from, ReservationStatus to) =>
        (from, to) switch
        {
            (ReservationStatus.Pending, ReservationStatus.ReadyForPickup) => true,
            (ReservationStatus.Pending, ReservationStatus.Cancelled) => true,
            (ReservationStatus.ReadyForPickup, ReservationStatus.Completed) => true,
            (ReservationStatus.ReadyForPickup, ReservationStatus.Cancelled) => true,
            (ReservationStatus.ReadyForPickup, ReservationStatus.Expired) => true,
            _ => false
        };
}
