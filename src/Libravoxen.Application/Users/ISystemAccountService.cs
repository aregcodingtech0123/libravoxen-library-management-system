using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Users.Dtos;

namespace Libravoxen.Application.Users;

public interface ISystemAccountService
{
    Task<PagedResult<SystemAccountDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SystemAccountDto> CreateLibrarianAsync(
        CreateSystemAccountRequest request,
        CancellationToken cancellationToken = default);

    Task DeactivateLibrarianAsync(
        Guid accountId,
        Guid actingUserId,
        CancellationToken cancellationToken = default);
}