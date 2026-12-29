namespace Libravoxen.Application.Catalog.Languages;

public class LanguageService(ILanguageRepository languageRepository) : ILanguageService
{
    public async Task<IReadOnlyList<LanguageDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var languages = await languageRepository.ListAllAsync(cancellationToken);
        return languages
            .OrderBy(l => l.DisplayName)
            .ThenBy(l => l.Id)
            .Select(l => new LanguageDto(l.Id, l.IsoCode, l.DisplayName, l.NativeName))
            .ToList();
    }
}