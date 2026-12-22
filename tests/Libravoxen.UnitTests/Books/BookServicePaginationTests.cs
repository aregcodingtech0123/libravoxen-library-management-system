using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;
using Moq;

namespace Libravoxen.UnitTests.Books;

public class BookServicePaginationTests
{
    private readonly Mock<IBookRepository> _repository = new();
    private readonly Mock<ILoanRepository> _loanRepository = new();
    private readonly BookService _sut;

    public BookServicePaginationTests()
    {
        _loanRepository
            .Setup(r => r.HasLoansForBookAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _sut = new BookService(_repository.Object, _loanRepository.Object);
    }

    [Fact]
    public async Task ListAsync_DefaultPage_RequestsFirstPageFromRepository()
    {
        int capturedSkip = -1;
        int capturedTake = -1;
        _repository.Setup(r => r.ListAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<int, int, CancellationToken>((skip, take, _) =>
            {
                capturedSkip = skip;
                capturedTake = take;
            })
            .ReturnsAsync(new PagedList<Book>(Array.Empty<Book>(), 0));

        var result = await _sut.ListAsync(1, 20);

        Assert.Equal(0, capturedSkip);
        Assert.Equal(20, capturedTake);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
    }

    [Fact]
    public async Task ListAsync_WhenBeyondLastPage_ReturnsEmptyItemsWithAccurateMetadata()
    {
        _repository.Setup(r => r.ListAsync(20, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedList<Book>(Array.Empty<Book>(), 15));

        var result = await _sut.ListAsync(3, 10);

        Assert.Empty(result.Items);
        Assert.Equal(3, result.Page);
        Assert.Equal(15, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
    }

    [Fact]
    public async Task ListAsync_WhenPageInvalid_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.ListAsync(0, 20));
        _repository.Verify(r => r.ListAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}