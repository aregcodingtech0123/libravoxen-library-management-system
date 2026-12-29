using Libravoxen.Application.Catalog.Publishers;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories.Catalog;

public class PublisherRepository(LibravoxenDbContext dbContext) : IPublisherRepository
{
    public async Task<PagedList<Publisher>> ListAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Publishers.AsQueryable();
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.NormalizedName)
            .ThenBy(p => p.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Publisher>(items, totalCount);
    }

    public Task<Publisher?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Publishers.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Publisher?> GetByNormalizedNameAsync(string normalizedName, CancellationToken cancellationToken = default) =>
        dbContext.Publishers.FirstOrDefaultAsync(p => p.NormalizedName == normalizedName, cancellationToken);

    public Task<bool> IsReferencedByBookAsync(Guid publisherId, CancellationToken cancellationToken = default) =>
        dbContext.Books.AnyAsync(b => b.PublisherId == publisherId, cancellationToken);

    public Task AddAsync(Publisher publisher, CancellationToken cancellationToken = default) =>
        dbContext.Publishers.AddAsync(publisher, cancellationToken).AsTask();

    public void Update(Publisher publisher) => dbContext.Publishers.Update(publisher);

    public void Remove(Publisher publisher) => dbContext.Publishers.Remove(publisher);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
}