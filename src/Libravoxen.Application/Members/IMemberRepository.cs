using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Members;

public interface IMemberRepository
{
    Task<PagedList<Member>> ListAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<Member?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Member?> GetByMemberNumberAsync(string memberNumber, CancellationToken cancellationToken = default);

    Task<Member?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task AddAsync(Member member, CancellationToken cancellationToken = default);

    void Update(Member member);

    Task AcquireMemberLockAsync(Guid memberId, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}