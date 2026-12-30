namespace Libravoxen.Domain.Reservations;

public enum ReservationStatus
{
    Pending = 0,
    ReadyForPickup = 1,
    Completed = 2,
    Cancelled = 3,
    Expired = 4
}
