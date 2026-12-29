namespace Libravoxen.Application.Catalog.Languages;

public record LanguageDto(Guid Id, string IsoCode, string DisplayName, string? NativeName);