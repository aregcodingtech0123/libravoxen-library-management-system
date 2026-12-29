using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libravoxen.Infrastructure.Persistence.Configurations;

public class AuthorConfiguration : IEntityTypeConfiguration<Author>
{
    public void Configure(EntityTypeBuilder<Author> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.DisplayName).HasMaxLength(300).IsRequired();
        builder.Property(a => a.NormalizedName).HasMaxLength(300).IsRequired();

        builder.HasIndex(a => a.NormalizedName).IsUnique();
    }
}