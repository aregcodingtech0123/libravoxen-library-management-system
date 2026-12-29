using Libravoxen.Application.Catalog.Languages;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories.Catalog;

public class LanguageRepository(LibravoxenDbContext dbContext) : ILanguageRepository
{
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Languages.AnyAsync(l => l.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Language>> ListAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Languages.AsNoTracking().ToListAsync(cancellationToken);
}