using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Languages;

public interface ILanguageRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Language>> ListAllAsync(CancellationToken cancellationToken = default);
}