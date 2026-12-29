namespace Libravoxen.Application.Catalog.Languages;

public interface ILanguageService
{
    Task<IReadOnlyList<LanguageDto>> ListAsync(CancellationToken cancellationToken = default);
}