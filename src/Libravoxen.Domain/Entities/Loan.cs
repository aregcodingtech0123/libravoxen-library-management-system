namespace Libravoxen.Domain.Entities;

/// <summary>
/// A lending record linking a member to a physical copy for a period of time.
/// Active loan: <see cref="ReturnedAtUtc"/> is null.
/// </summary>
public class Loan
{
    public Guid Id { get; set; }

    public Guid MemberId { get; set; }

    public Member Member { get; set; } = null!;

    public Guid BookCopyId { get; set; }

    public BookCopy BookCopy { get; set; } = null!;

    public DateTime CheckedOutAtUtc { get; set; }

    public DateTime DueAtUtc { get; set; }

    public DateTime? ReturnedAtUtc { get; set; }
}