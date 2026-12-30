namespace Libravoxen.Domain.Entities;

/// <summary>
/// Per-title FIFO ticket allocator. <see cref="NextTicket"/> is the next value to assign.
/// </summary>
public class BookReservationCounters
{
    public Guid BookId { get; set; }

    public Book Book { get; set; } = null!;

    public long NextTicket { get; set; }
}
