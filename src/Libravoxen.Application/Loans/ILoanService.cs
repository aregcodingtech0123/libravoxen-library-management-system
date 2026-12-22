using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;

namespace Libravoxen.Application.Loans;

public interface ILoanService
{
    Task<PagedResult<LoanDto>> ListAsync(
        LoanListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<LoanDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<LoanDto> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default);

    Task<LoanDto> ReturnAsync(Guid loanId, CancellationToken cancellationToken = default);
}