using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Members.Dtos;

namespace Libravoxen.Application.Members;

public interface IMemberService
{
    Task<PagedResult<MemberDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    Task<MemberDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<MemberDto> CreateAsync(CreateMemberRequest request, CancellationToken cancellationToken = default);

    Task<MemberDto> UpdateAsync(Guid id, UpdateMemberRequest request, CancellationToken cancellationToken = default);

    Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
}