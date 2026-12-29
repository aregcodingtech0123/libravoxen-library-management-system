using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Persistence.Catalog;

internal static class PublisherDeleteGuard
{
    public static async Task ValidateAsync(LibravoxenDbContext dbContext, CancellationToken cancellationToken)
    {
        var deletedPublisherIds = dbContext.ChangeTracker
            .Entries<Publisher>()
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => e.Entity.Id)
            .Distinct()
            .ToList();

        if (deletedPublisherIds.Count == 0)
        {
            return;
        }

        var referencedIds = await dbContext.Books
            .AsNoTracking()
            .Where(b => b.PublisherId != null && deletedPublisherIds.Contains(b.PublisherId.Value))
            .Select(b => b.PublisherId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (referencedIds.Count == 0)
        {
            return;
        }

        throw new ConflictException(
            "Cannot delete a publisher that is referenced by one or more books. Remove or reassign book publisher references first.");
    }

    public static void Validate(LibravoxenDbContext dbContext)
    {
        ValidateAsync(dbContext, CancellationToken.None).GetAwaiter().GetResult();
    }
}