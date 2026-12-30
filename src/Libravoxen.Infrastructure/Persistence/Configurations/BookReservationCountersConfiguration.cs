using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libravoxen.Infrastructure.Persistence.Configurations;

public class BookReservationCountersConfiguration : IEntityTypeConfiguration<BookReservationCounters>
{
    public void Configure(EntityTypeBuilder<BookReservationCounters> builder)
    {
        builder.ToTable("BookReservationCounters");
        builder.HasKey(c => c.BookId);

        builder.Property(c => c.NextTicket).IsRequired();

        builder.HasOne(c => c.Book)
            .WithMany()
            .HasForeignKey(c => c.BookId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
