using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libravoxen.Infrastructure.Persistence.Configurations;

public class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> builder)
    {
        builder.ToTable(tb => tb.UseSqlOutputClause(false));
        builder.HasKey(l => l.Id);

        builder.Property(l => l.CheckedOutAtUtc).IsRequired();
        builder.Property(l => l.DueAtUtc).IsRequired();
        builder.Property(l => l.ReturnedAtUtc);

        builder.HasOne(l => l.Member)
            .WithMany()
            .HasForeignKey(l => l.MemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.BookCopy)
            .WithMany()
            .HasForeignKey(l => l.BookCopyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.BookCopyId)
            .IsUnique()
            .HasFilter("[ReturnedAtUtc] IS NULL")
            .HasDatabaseName("IX_Loans_BookCopyId_Active");
    }
}