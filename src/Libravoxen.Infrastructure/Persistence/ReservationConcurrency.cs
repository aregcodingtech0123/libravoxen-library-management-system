using Libravoxen.Domain.Entities;

namespace Libravoxen.Infrastructure.Persistence;

public static class ReservationConcurrency
{
    public static void InitializeToken(Reservation reservation)
    {
        if (reservation.RowVersion is { Length: > 0 })
        {
            return;
        }

        reservation.RowVersion = CreateToken();
    }

    public static void RefreshToken(Reservation reservation) =>
        reservation.RowVersion = CreateToken();

    private static byte[] CreateToken()
    {
        var token = new byte[8];
        Random.Shared.NextBytes(token);
        return token;
    }
}
