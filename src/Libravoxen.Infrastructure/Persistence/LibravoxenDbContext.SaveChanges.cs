using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Persistence;

public partial class LibravoxenDbContext
{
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