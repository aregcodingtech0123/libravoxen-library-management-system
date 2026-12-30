using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libravoxen.Infrastructure.Persistence.Configurations;

public class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public const string StatusCheckName = "CK_Reservations_Status";
    public const string StatusColumnsCheckName = "CK_Reservations_StatusColumns";
    public const string AssignedBookCopyCheckName = "CK_Reservations_AssignedBookCopyId";

    public const string StatusCheckSql =
        "[Status] IN ('Pending','ReadyForPickup','Completed','Cancelled','Expired')";

    public const string StatusColumnsCheckSql = """
        (
          ([Status] = 'Pending' AND [BookCopyId] IS NULL AND [ReadyAtUtc] IS NULL AND [PickupDeadlineUtc] IS NULL
            AND [CompletedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [ExpiredAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)
          OR
          ([Status] = 'ReadyForPickup' AND [BookCopyId] IS NOT NULL AND [ReadyAtUtc] IS NOT NULL AND [PickupDeadlineUtc] IS NOT NULL
            AND [CompletedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [ExpiredAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)
          OR
          ([Status] = 'Completed' AND [BookCopyId] IS NOT NULL AND [FulfilledLoanId] IS NOT NULL AND [CompletedAtUtc] IS NOT NULL
            AND [CancelledAtUtc] IS NULL AND [ExpiredAtUtc] IS NULL)
          OR
          ([Status] = 'Cancelled' AND [CancelledAtUtc] IS NOT NULL AND [CancelledBy] IS NOT NULL
            AND [BookCopyId] IS NULL AND [ExpiredAtUtc] IS NULL AND [CompletedAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)
          OR
          ([Status] = 'Expired' AND [ExpiredAtUtc] IS NOT NULL
            AND [BookCopyId] IS NULL AND [CancelledAtUtc] IS NULL AND [CompletedAtUtc] IS NULL AND [FulfilledLoanId] IS NULL)
        )
        """;

    public const string AssignedBookCopyCheckSql =
        "([AssignedBookCopyId] IS NULL) OR ([Status] IN ('ReadyForPickup','Completed','Cancelled','Expired'))";

    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable(tb =>
        {
            tb.UseSqlOutputClause(false);
            tb.HasCheckConstraint(StatusCheckName, StatusCheckSql);
            tb.HasCheckConstraint(StatusColumnsCheckName, StatusColumnsCheckSql);
            tb.HasCheckConstraint(AssignedBookCopyCheckName, AssignedBookCopyCheckSql);
        });

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.QueueTicket).IsRequired();
        builder.Property(r => r.ReservedAtUtc).IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.CreatedByUserId).IsRequired();
        builder.Property(r => r.CancelledBy).HasMaxLength(16);
        builder.Property(r => r.CancellationReason).HasMaxLength(500);

        builder.Property(r => r.RowVersion)
            .IsRowVersion();

        builder.HasOne(r => r.Member)
            .WithMany()
            .HasForeignKey(r => r.MemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Book)
            .WithMany()
            .HasForeignKey(r => r.BookId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.BookCopy)
            .WithMany()
            .HasForeignKey(r => r.BookCopyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.AssignedBookCopy)
            .WithMany()
            .HasForeignKey(r => r.AssignedBookCopyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.FulfilledLoan)
            .WithMany()
            .HasForeignKey(r => r.FulfilledLoanId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.CancelledByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.ExpiredByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.MemberId, r.BookId })
            .IsUnique()
            .HasFilter("[Status] IN ('Pending', 'ReadyForPickup')")
            .HasDatabaseName("IX_Reservations_Member_Book_Active");

        builder.HasIndex(r => r.BookCopyId)
            .IsUnique()
            .HasFilter("[Status] = 'ReadyForPickup'")
            .HasDatabaseName("IX_Reservations_BookCopy_Ready");

        builder.HasIndex(r => new { r.BookId, r.QueueTicket })
            .IsUnique()
            .HasDatabaseName("IX_Reservations_Book_QueueTicket");

        builder.HasIndex(r => r.FulfilledLoanId)
            .IsUnique()
            .HasFilter("[FulfilledLoanId] IS NOT NULL")
            .HasDatabaseName("IX_Reservations_FulfilledLoanId");

        builder.HasIndex(r => r.AssignedBookCopyId)
            .HasDatabaseName("IX_Reservations_AssignedBookCopyId");

        builder.HasIndex(r => new { r.BookId, r.Status, r.QueueTicket })
            .HasDatabaseName("IX_Reservations_Book_Status_Ticket");

        builder.HasIndex(r => new { r.MemberId, r.Status })
            .HasDatabaseName("IX_Reservations_Member_Status");

        builder.HasIndex(r => r.PickupDeadlineUtc)
            .HasFilter("[Status] = 'ReadyForPickup'")
            .HasDatabaseName("IX_Reservations_PickupDeadline");
    }
}
