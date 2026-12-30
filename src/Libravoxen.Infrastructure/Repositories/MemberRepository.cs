using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Members;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories;

public class MemberRepository(LibravoxenDbContext dbContext) : IMemberRepository
{
    public async Task<PagedList<Member>> ListAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Members.AsQueryable();
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(m => m.LastName)
            .ThenBy(m => m.FirstName)
            .ThenBy(m => m.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Member>(items, totalCount);
    }

    public async Task<Member?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Members.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task<Member?> GetByMemberNumberAsync(string memberNumber, CancellationToken cancellationToken = default) =>
        await dbContext.Members.FirstOrDefaultAsync(m => m.MemberNumber == memberNumber, cancellationToken);

    public async Task<Member?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        await dbContext.Members.FirstOrDefaultAsync(m => m.Email == email, cancellationToken);

    public async Task AddAsync(Member member, CancellationToken cancellationToken = default) =>
        await dbContext.Members.AddAsync(member, cancellationToken);

    public void Update(Member member) => dbContext.Members.Update(member);

    public async Task AcquireMemberLockAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM Members WITH (UPDLOCK, HOLDLOCK) WHERE Id = {memberId}",
            cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
}