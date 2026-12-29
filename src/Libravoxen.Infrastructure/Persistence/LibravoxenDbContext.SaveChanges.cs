using Libravoxen.Infrastructure.Persistence.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Persistence;

public partial class LibravoxenDbContext
{
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await PublisherDeleteGuard.ValidateAsync(this, cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        PublisherDeleteGuard.Validate(this);
        return base.SaveChanges();
    }

    public async Task SaveChangesWithConflictTranslationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(ex);
            if (conflict is not null)
            {
                throw conflict;
            }

            throw;
        }
    }
}