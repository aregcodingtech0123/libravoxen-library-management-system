using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Loans;

public class LoanService(
    ILoanRepository loanRepository,
    IMemberRepository memberRepository,
    IBookRepository bookRepository,
    TimeProvider timeProvider) : ILoanService
{
    private const int DefaultLoanPeriodDays = 14;
    private const int MaxActiveLoansPerMember = 5;

    public const string MaxActiveLoansPerMemberMessage =
        "This member has reached the maximum of 5 active loans.";

    public async Task<PagedResult<LoanDto>> ListAsync(
        LoanListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (filter.OverdueOnly == true && filter.ActiveOnly == false)
        {
            throw new ValidationException(
                "overdueOnly cannot be used together with activeOnly=false.");
        }

        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var repositoryFilter = filter.OverdueOnly == true
            ? filter with { OverdueAsOfUtc = utcNow }
            : filter with { OverdueAsOfUtc = null };

        var loans = await loanRepository.ListAsync(repositoryFilter, skip, pageSize, cancellationToken);
        var items = loans.Items.Select(l => MapToDto(l, utcNow)).ToList();
        return PaginationValidator.Create(items, page, pageSize, loans.TotalCount);
    }

    public async Task<LoanDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var loan = await loanRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Loan '{id}' was not found.");

        return MapToDto(loan, utcNow);
    }

    public async Task<LoanDto> CheckoutAsync(
        CheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var memberId = request.MemberId;
        var bookCopyId = request.BookCopyId;

        var member = await memberRepository.GetByIdAsync(memberId, cancellationToken)
            ?? throw new NotFoundException($"Member '{memberId}' was not found.");

        if (!member.IsActive)
        {
            throw new ConflictException("Cannot check out books to an inactive member.");
        }

        _ = await bookRepository.GetCopyByIdAsync(bookCopyId, cancellationToken)
            ?? throw new NotFoundException($"Book copy '{bookCopyId}' was not found.");

        if (await loanRepository.HasActiveLoanForBookCopyAsync(bookCopyId, cancellationToken))
        {
            throw new ConflictException("This copy is already on loan.");
        }

        if (await loanRepository.CountActiveLoansForMemberAsync(memberId, cancellationToken)
            >= MaxActiveLoansPerMember)
        {
            throw new ConflictException(MaxActiveLoansPerMemberMessage);
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var loan = new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            BookCopyId = bookCopyId,
            CheckedOutAtUtc = utcNow,
            DueAtUtc = utcNow.AddDays(DefaultLoanPeriodDays),
            ReturnedAtUtc = null
        };

        await loanRepository.AddAsync(loan, cancellationToken);
        await loanRepository.SaveChangesAsync(cancellationToken);

        var persisted = await loanRepository.GetByIdAsync(loan.Id, cancellationToken)
            ?? throw new NotFoundException($"Loan '{loan.Id}' was not found after checkout.");

        return MapToDto(persisted, utcNow);
    }

    public async Task<LoanDto> ReturnAsync(Guid loanId, CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var loan = await loanRepository.GetByIdAsync(loanId, cancellationToken)
            ?? throw new NotFoundException($"Loan '{loanId}' was not found.");

        if (loan.ReturnedAtUtc is not null)
        {
            return MapToDto(loan, utcNow);
        }

        loan.ReturnedAtUtc = utcNow;
        loanRepository.Update(loan);
        await loanRepository.SaveChangesAsync(cancellationToken);

        var reloaded = await loanRepository.GetByIdAsync(loanId, cancellationToken)
            ?? throw new NotFoundException($"Loan '{loanId}' was not found after return.");

        return MapToDto(reloaded, utcNow);
    }

    private static bool IsOverdue(Loan loan, DateTime utcNow) =>
        loan.ReturnedAtUtc is null && utcNow > loan.DueAtUtc;

    private static LoanDto MapToDto(Loan loan, DateTime utcNow) =>
        new(
            loan.Id,
            loan.MemberId,
            loan.BookCopyId,
            loan.BookCopy.Barcode,
            loan.BookCopy.Book.Title,
            loan.CheckedOutAtUtc,
            loan.DueAtUtc,
            loan.ReturnedAtUtc,
            loan.ReturnedAtUtc is null,
            IsOverdue(loan, utcNow));
}