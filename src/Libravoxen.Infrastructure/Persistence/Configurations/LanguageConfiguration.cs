using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libravoxen.Infrastructure.Persistence.Configurations;

public class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.HasKey(l => l.Id);

        builder.Property(l => l.IsoCode).HasMaxLength(3).IsRequired();
        builder.Property(l => l.DisplayName).HasMaxLength(100).IsRequired();
        builder.Property(l => l.NativeName).HasMaxLength(100);

        builder.HasIndex(l => l.IsoCode).IsUnique().HasDatabaseName("IX_Languages_IsoCode");

        builder.HasData(
            new Language
            {
                Id = CatalogLanguageIds.Turkish,
                IsoCode = "tr",
                DisplayName = "Turkish",
                NativeName = "Türkçe"
            },
            new Language
            {
                Id = CatalogLanguageIds.English,
                IsoCode = "en",
                DisplayName = "English",
                NativeName = "English"
            },
            new Language
            {
                Id = CatalogLanguageIds.Undetermined,
                IsoCode = "und",
                DisplayName = "Undetermined",
                NativeName = null
            });
    }
}