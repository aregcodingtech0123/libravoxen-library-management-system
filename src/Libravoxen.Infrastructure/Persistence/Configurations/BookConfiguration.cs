using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libravoxen.Infrastructure.Persistence.Configurations;

public class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> builder)
    {
        builder.HasKey(b => b.Id);

        builder.Property(b => b.Title).HasMaxLength(500).IsRequired();
        builder.Property(b => b.Isbn).HasMaxLength(32).IsRequired();
        builder.Property(b => b.Author).HasMaxLength(300).IsRequired();
        builder.Property(b => b.LegacyAuthor).HasMaxLength(300);
        builder.Property(b => b.BibliographicIncomplete).HasDefaultValue(false);
        builder.Property(b => b.RequiresAuthorReview).HasDefaultValue(false);
        builder.Property(b => b.LanguageId).IsRequired();

        builder.HasIndex(b => b.Isbn).IsUnique();
        builder.HasIndex(b => b.Title);
        builder.HasIndex(b => b.PublicationYear);
        builder.HasIndex(b => b.PublisherId);
        builder.HasIndex(b => b.LanguageId);

        builder.HasOne(b => b.Language)
            .WithMany(l => l.Books)
            .HasForeignKey(b => b.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Publisher)
            .WithMany(p => p.Books)
            .HasForeignKey(b => b.PublisherId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Copies)
            .WithOne(c => c.Book)
            .HasForeignKey(c => c.BookId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}