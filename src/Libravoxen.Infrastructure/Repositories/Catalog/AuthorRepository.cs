using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories.Catalog;

public class AuthorRepository(LibravoxenDbContext dbContext) : IAuthorRepository
{
    public async Task<PagedList<Author>> ListAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Authors.AsQueryable();
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(a => a.NormalizedName)
            .ThenBy(a => a.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Author>(items, totalCount);
    }

    public Task<Author?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Authors.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Author?> GetByNormalizedNameAsync(string normalizedName, CancellationToken cancellationToken = default) =>
        dbContext.Authors.FirstOrDefaultAsync(a => a.NormalizedName == normalizedName, cancellationToken);

    public Task<bool> IsReferencedByBookAuthorAsync(Guid authorId, CancellationToken cancellationToken = default) =>
        dbContext.BookAuthors.AnyAsync(ba => ba.AuthorId == authorId, cancellationToken);

    public Task AddAsync(Author author, CancellationToken cancellationToken = default) =>
        dbContext.Authors.AddAsync(author, cancellationToken).AsTask();

    public void Update(Author author) => dbContext.Authors.Update(author);

    public void Remove(Author author) => dbContext.Authors.Remove(author);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
}