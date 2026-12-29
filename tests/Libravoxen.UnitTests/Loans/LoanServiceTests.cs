using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Loans.Dtos;
using Libravoxen.Application.Members;
using Libravoxen.Domain.Entities;
using Libravoxen.UnitTests.Support;
using Moq;

namespace Libravoxen.UnitTests.Loans;

public class LoanServiceTests
{
    private readonly Mock<ILoanRepository> _loanRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IBookRepository> _bookRepository = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2025, 6, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly LoanService _sut;

    public LoanServiceTests()
    {
        _loanRepository
            .Setup(r => r.CountActiveLoansForMemberAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _sut = new LoanService(
            _loanRepository.Object,
            _memberRepository.Object,
            _bookRepository.Object,
            _timeProvider);
    }

    [Fact]
    public async Task GetByIdAsync_WhenMissing_ThrowsNotFound()
    {
        _loanRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Loan?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetByIdAsync_MapsBarcodeTitleAndActiveFlag()
    {
        var loanId = Guid.NewGuid();
        var loan = CreateLoanWithDetails(loanId);
        _loanRepository.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>())).ReturnsAsync(loan);

        var dto = await _sut.GetByIdAsync(loanId);

        Assert.Equal("BC-42", dto.Barcode);
        Assert.Equal("Dune", dto.BookTitle);
        Assert.True(dto.IsActive);
    }

    [Fact]
    public async Task ListAsync_PassesFilterToRepository()
    {
        var filter = new LoanListFilter(MemberId: Guid.NewGuid(), ActiveOnly: true);
        _loanRepository.Setup(r => r.ListAsync(filter, 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedList<Loan>(Array.Empty<Loan>(), 0));

        var result = await _sut.ListAsync(filter, 1, 20);

        Assert.Empty(result.Items);
        _loanRepository.Verify(r => r.ListAsync(filter, 0, 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ListAsync_WhenOverdueOnly_SetsOverdueAsOfUtcFromTimeProvider()
    {
        var filter = new LoanListFilter(OverdueOnly: true);
        LoanListFilter? captured = null;
        _loanRepository.Setup(r => r.ListAsync(It.IsAny<LoanListFilter>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<LoanListFilter, int, int, CancellationToken>((f, _, _, _) => captured = f)
            .ReturnsAsync(new PagedList<Loan>(Array.Empty<Loan>(), 0));

        await _sut.ListAsync(filter, 1, 20);

        Assert.NotNull(captured);
        Assert.True(captured.OverdueOnly);
        Assert.Equal(_timeProvider.GetUtcNow().UtcDateTime, captured.OverdueAsOfUtc);
    }

    [Fact]
    public async Task ListAsync_WhenOverdueOnly_IgnoresCallerSuppliedOverdueAsOfUtc()
    {
        var callerInstant = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var filter = new LoanListFilter(OverdueOnly: true, OverdueAsOfUtc: callerInstant);
        LoanListFilter? captured = null;
        _loanRepository.Setup(r => r.ListAsync(It.IsAny<LoanListFilter>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<LoanListFilter, int, int, CancellationToken>((f, _, _, _) => captured = f)
            .ReturnsAsync(new PagedList<Loan>(Array.Empty<Loan>(), 0));

        await _sut.ListAsync(filter, 1, 20);

        Assert.NotNull(captured);
        Assert.Equal(_timeProvider.GetUtcNow().UtcDateTime, captured.OverdueAsOfUtc);
        Assert.NotEqual(callerInstant, captured.OverdueAsOfUtc);
    }

    [Fact]
    public async Task ListAsync_WhenNotOverdueOnly_ClearsCallerSuppliedOverdueAsOfUtc()
    {
        var filter = new LoanListFilter(
            MemberId: Guid.NewGuid(),
            OverdueAsOfUtc: new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        LoanListFilter? captured = null;
        _loanRepository.Setup(r => r.ListAsync(It.IsAny<LoanListFilter>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<LoanListFilter, int, int, CancellationToken>((f, _, _, _) => captured = f)
            .ReturnsAsync(new PagedList<Loan>(Array.Empty<Loan>(), 0));

        await _sut.ListAsync(filter, 1, 20);

        Assert.NotNull(captured);
        Assert.Null(captured.OverdueAsOfUtc);
    }

    [Fact]
    public async Task ListAsync_WhenOverdueOnlyAndActiveOnlyFalse_ThrowsValidation()
    {
        var filter = new LoanListFilter(OverdueOnly: true, ActiveOnly: false);

        await Assert.ThrowsAsync<ValidationException>(() => _sut.ListAsync(filter, 1, 20));
        _loanRepository.Verify(r => r.ListAsync(It.IsAny<LoanListFilter>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    public async Task GetByIdAsync_ComputesIsOverdueForActiveLoan(int dueOffsetDays, bool expectedOverdue)
    {
        var loanId = Guid.NewGuid();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var loan = CreateLoanWithDetails(loanId);
        loan.DueAtUtc = utcNow.AddDays(dueOffsetDays);
        _loanRepository.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>())).ReturnsAsync(loan);

        var dto = await _sut.GetByIdAsync(loanId);

        Assert.Equal(expectedOverdue, dto.IsOverdue);
    }

    [Fact]
    public async Task GetByIdAsync_WhenDueExactlyAtUtcNow_IsNotOverdue()
    {
        var loanId = Guid.NewGuid();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var loan = CreateLoanWithDetails(loanId);
        loan.DueAtUtc = utcNow;
        _loanRepository.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>())).ReturnsAsync(loan);

        var dto = await _sut.GetByIdAsync(loanId);

        Assert.False(dto.IsOverdue);
    }

    [Fact]
    public async Task GetByIdAsync_WhenReturned_IsNeverOverdueEvenIfDueDatePassed()
    {
        var loanId = Guid.NewGuid();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var loan = CreateLoanWithDetails(loanId);
        loan.DueAtUtc = utcNow.AddDays(-10);
        loan.ReturnedAtUtc = utcNow.AddDays(-5);
        _loanRepository.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>())).ReturnsAsync(loan);

        var dto = await _sut.GetByIdAsync(loanId);

        Assert.False(dto.IsOverdue);
        Assert.False(dto.IsActive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task CheckoutAsync_WhenBelowMemberActiveLoanLimit_Proceeds(int activeLoanCount)
    {
        var memberId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        SetupSuccessfulCheckoutPrerequisites(memberId, copyId);
        _loanRepository.Setup(r => r.CountActiveLoansForMemberAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(activeLoanCount);
        _loanRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => CreateLoanWithDetails(id));

        await _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = copyId });

        _loanRepository.Verify(r => r.AddAsync(It.IsAny<Loan>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckoutAsync_WhenMemberAlreadyHasFiveActiveLoans_ThrowsConflict()
    {
        var memberId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        SetupSuccessfulCheckoutPrerequisites(memberId, copyId);
        _loanRepository.Setup(r => r.CountActiveLoansForMemberAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(5);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = copyId }));

        Assert.Equal(LoanService.MaxActiveLoansPerMemberMessage, ex.Message);
        _loanRepository.Verify(r => r.AddAsync(It.IsAny<Loan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckoutAsync_WhenValid_CreatesLoanWithFourteenDayDueDateInUtc()
    {
        var memberId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var member = new Member
        {
            Id = memberId,
            MemberNumber = "M1",
            FirstName = "A",
            LastName = "B",
            Email = "a@b.com",
            IsActive = true,
            JoinedAtUtc = DateTime.UtcNow
        };
        var copy = new BookCopy { Id = copyId, BookId = Guid.NewGuid(), Barcode = "BC-1" };

        _memberRepository.Setup(r => r.GetByIdAsync(memberId, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        _bookRepository.Setup(r => r.GetCopyByIdAsync(copyId, It.IsAny<CancellationToken>())).ReturnsAsync(copy);
        _loanRepository.Setup(r => r.HasActiveLoanForBookCopyAsync(copyId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        Loan? captured = null;
        _loanRepository.Setup(r => r.AddAsync(It.IsAny<Loan>(), It.IsAny<CancellationToken>()))
            .Callback<Loan, CancellationToken>((l, _) => captured = l)
            .Returns(Task.CompletedTask);
        _loanRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _loanRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => CreateLoanWithDetails(id));

        var dto = await _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = copyId });

        Assert.NotNull(captured);
        Assert.Null(captured.ReturnedAtUtc);
        Assert.Equal(new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc), captured.CheckedOutAtUtc);
        Assert.Equal(captured.CheckedOutAtUtc.AddDays(14), captured.DueAtUtc);
        Assert.Equal(captured.Id, dto.Id);
    }

    [Fact]
    public async Task CheckoutAsync_WhenMemberMissing_ThrowsNotFound()
    {
        var memberId = Guid.NewGuid();
        _memberRepository.Setup(r => r.GetByIdAsync(memberId, It.IsAny<CancellationToken>())).ReturnsAsync((Member?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task CheckoutAsync_WhenMemberInactive_ThrowsConflict()
    {
        var memberId = Guid.NewGuid();
        _memberRepository.Setup(r => r.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = memberId,
                MemberNumber = "M1",
                FirstName = "A",
                LastName = "B",
                Email = "a@b.com",
                IsActive = false,
                JoinedAtUtc = DateTime.UtcNow
            });

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task CheckoutAsync_WhenCopyMissing_ThrowsNotFound()
    {
        var memberId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        _memberRepository.Setup(r => r.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = memberId,
                MemberNumber = "M1",
                FirstName = "A",
                LastName = "B",
                Email = "a@b.com",
                IsActive = true,
                JoinedAtUtc = DateTime.UtcNow
            });
        _bookRepository.Setup(r => r.GetCopyByIdAsync(copyId, It.IsAny<CancellationToken>())).ReturnsAsync((BookCopy?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = copyId }));
    }

    [Fact]
    public async Task CheckoutAsync_WhenCopyAlreadyOnLoan_ThrowsConflict()
    {
        var memberId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        _memberRepository.Setup(r => r.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = memberId,
                MemberNumber = "M1",
                FirstName = "A",
                LastName = "B",
                Email = "a@b.com",
                IsActive = true,
                JoinedAtUtc = DateTime.UtcNow
            });
        _bookRepository.Setup(r => r.GetCopyByIdAsync(copyId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BookCopy { Id = copyId, BookId = Guid.NewGuid(), Barcode = "BC" });
        _loanRepository.Setup(r => r.HasActiveLoanForBookCopyAsync(copyId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CheckoutAsync(new CheckoutRequest { MemberId = memberId, BookCopyId = copyId }));
    }

    [Fact]
    public async Task ReturnAsync_WhenActive_SetsReturnedAtUtcAndSavesOnce()
    {
        var loanId = Guid.NewGuid();
        var loan = CreateLoanWithDetails(loanId);
        _loanRepository.SetupSequence(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(loan)
            .ReturnsAsync(() =>
            {
                loan.ReturnedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
                return loan;
            });
        _loanRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var dto = await _sut.ReturnAsync(loanId);

        Assert.Equal(_timeProvider.GetUtcNow().UtcDateTime, dto.ReturnedAtUtc);
        Assert.False(dto.IsActive);
        _loanRepository.Verify(r => r.Update(loan), Times.Once);
        _loanRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReturnAsync_WhenMissing_ThrowsNotFound()
    {
        _loanRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Loan?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ReturnAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ReturnAsync_WhenAlreadyReturned_DoesNotSaveAgain()
    {
        var loanId = Guid.NewGuid();
        var returnedAt = new DateTime(2025, 1, 5, 8, 0, 0, DateTimeKind.Utc);
        var loan = CreateLoanWithDetails(loanId);
        loan.ReturnedAtUtc = returnedAt;
        _loanRepository.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>())).ReturnsAsync(loan);

        var dto = await _sut.ReturnAsync(loanId);

        Assert.Equal(returnedAt, dto.ReturnedAtUtc);
        Assert.False(dto.IsActive);
        _loanRepository.Verify(r => r.Update(It.IsAny<Loan>()), Times.Never);
        _loanRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private void SetupSuccessfulCheckoutPrerequisites(Guid memberId, Guid copyId)
    {
        _memberRepository.Setup(r => r.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = memberId,
                MemberNumber = "M1",
                FirstName = "A",
                LastName = "B",
                Email = "a@b.com",
                IsActive = true,
                JoinedAtUtc = DateTime.UtcNow
            });
        _bookRepository.Setup(r => r.GetCopyByIdAsync(copyId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BookCopy { Id = copyId, BookId = Guid.NewGuid(), Barcode = "BC-1" });
        _loanRepository.Setup(r => r.HasActiveLoanForBookCopyAsync(copyId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _loanRepository.Setup(r => r.AddAsync(It.IsAny<Loan>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _loanRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
    }

    private static Loan CreateLoanWithDetails(Guid loanId) =>
        new()
        {
            Id = loanId,
            MemberId = Guid.NewGuid(),
            BookCopyId = Guid.NewGuid(),
            CheckedOutAtUtc = DateTime.UtcNow.AddDays(-1),
            DueAtUtc = DateTime.UtcNow.AddDays(13),
            ReturnedAtUtc = null,
            BookCopy = new BookCopy
            {
                Id = Guid.NewGuid(),
                BookId = Guid.NewGuid(),
                Barcode = "BC-42",
                Book = new Book { Id = Guid.NewGuid(), Title = "Dune", Isbn = "1", LanguageId = Libravoxen.Domain.Catalog.CatalogLanguageIds.Undetermined }
            }
        };
}