using Libravoxen.Application.Books;
using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Categories;
using Libravoxen.Application.Catalog.Languages;
using Libravoxen.Application.Catalog.Publishers;
using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;
using Moq;

namespace Libravoxen.UnitTests.Books;

public class BookServiceTests
{
    private readonly Mock<IBookRepository> _repository = new();
    private readonly Mock<ILoanRepository> _loanRepository = new();
    private readonly Mock<IReservationRepository> _reservationRepository = new();
    private readonly Mock<ILibravoxenTransactionCoordinator> _coordinator = new();
    private readonly Mock<IAuthorRepository> _authorRepository = new();
    private readonly Mock<IPublisherRepository> _publisherRepository = new();
    private readonly Mock<ICategoryRepository> _categoryRepository = new();
    private readonly Mock<ILanguageRepository> _languageRepository = new();
    private readonly Mock<IBookAuthorRepository> _bookAuthorRepository = new();
    private readonly Mock<IBookCategoryRepository> _bookCategoryRepository = new();
    private readonly BookService _sut;

    public BookServiceTests()
    {
        _loanRepository
            .Setup(r => r.HasLoansForBookAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _languageRepository
            .Setup(r => r.ExistsAsync(CatalogLanguageIds.Undetermined, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _bookAuthorRepository
            .Setup(r => r.ReplaceAuthorsForBookAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _bookCategoryRepository
            .Setup(r => r.ReplaceCategoriesForBookAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _repository
            .Setup(r => r.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, CancellationToken>((action, cancellationToken) => action(cancellationToken));
        _coordinator
            .Setup(c => c.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                true,
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task> action,
                bool _,
                CancellationToken ct) => action(ct));
        _reservationRepository
            .Setup(r => r.HasReservationsForBookAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _reservationRepository
            .Setup(r => r.HasReservationsForBookCopyAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _reservationRepository
            .Setup(r => r.RemoveCounterIfExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _sut = new BookService(
            _repository.Object,
            _loanRepository.Object,
            _reservationRepository.Object,
            _coordinator.Object,
            _authorRepository.Object,
            _publisherRepository.Object,
            _categoryRepository.Object,
            _languageRepository.Object,
            _bookAuthorRepository.Object,
            _bookCategoryRepository.Object);
    }

    [Fact]
    public async Task CreateAsync_WhenIsbnIsUnique_PersistsAndReturnsDto()
    {
        var authorId = Guid.NewGuid();
        _authorRepository.Setup(r => r.GetByIdAsync(authorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Author { Id = authorId, DisplayName = "Herbert", NormalizedName = "HERBERT" });

        _repository.Setup(r => r.GetByIsbnAsync("978-1", It.IsAny<CancellationToken>())).ReturnsAsync((Book?)null);
        Book? captured = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Book>(), It.IsAny<CancellationToken>()))
            .Callback<Book, CancellationToken>((b, _) => captured = b)
            .Returns(Task.CompletedTask);
        _repository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) =>
            {
                if (captured is null || captured.Id != id)
                {
                    return null;
                }

                captured.Language = new Language
                {
                    Id = CatalogLanguageIds.Undetermined,
                    IsoCode = "und",
                    DisplayName = "Undetermined"
                };
                captured.BookAuthors =
                [
                    new BookAuthor
                    {
                        BookId = captured.Id,
                        AuthorId = authorId,
                        AuthorOrder = 1,
                        Author = new Author { Id = authorId, DisplayName = "Herbert", NormalizedName = "HERBERT" }
                    }
                ];
                return captured;
            });

        var result = await _sut.CreateAsync(new CreateBookRequest
        {
            Title = " Dune ",
            Isbn = " 978-1 ",
            LanguageId = CatalogLanguageIds.Undetermined,
            AuthorIds = [authorId],
            CategoryIds = []
        });

        Assert.NotNull(captured);
        Assert.Equal("Dune", captured.Title);
        Assert.Equal("978-1", captured.Isbn);
        Assert.Null(captured.LegacyAuthor);
        Assert.Equal(captured.Id, result.Id);
        Assert.Equal(0, result.CopyCount);
        Assert.Single(result.Authors);
        Assert.Equal("Herbert", result.Authors[0].DisplayName);
    }

    [Fact]
    public async Task CreateAsync_WhenIsbnExists_ThrowsConflict()
    {
        _repository.Setup(r => r.GetByIsbnAsync("978-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Book { Id = Guid.NewGuid(), Title = "X", Isbn = "978-1", LanguageId = CatalogLanguageIds.Undetermined });

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CreateAsync(new CreateBookRequest
            {
                Title = "A",
                Isbn = "978-1",
                LanguageId = CatalogLanguageIds.Undetermined,
                AuthorIds = [Guid.NewGuid()],
                CategoryIds = []
            }));
    }

    [Fact]
    public async Task GetByIdAsync_WhenMissing_ThrowsNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Book?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task AddCopyAsync_WhenBarcodeExists_ThrowsConflict()
    {
        var bookId = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Book { Id = bookId, Title = "T", Isbn = "1", LanguageId = CatalogLanguageIds.Undetermined });
        _repository.Setup(r => r.GetCopyByBarcodeAsync("BC-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BookCopy { Id = Guid.NewGuid(), BookId = bookId, Barcode = "BC-1" });

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.AddCopyAsync(bookId, new CreateBookCopyRequest { Barcode = "BC-1" }));
    }

    [Fact]
    public async Task AddCopyAsync_WhenBookMissing_ThrowsNotFound()
    {
        var bookId = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Book?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.AddCopyAsync(bookId, new CreateBookCopyRequest { Barcode = "BC-1" }));
    }

    [Fact]
    public async Task AddCopyAsync_WhenValid_PersistsCopy()
    {
        var bookId = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Book { Id = bookId, Title = "T", Isbn = "1", LanguageId = CatalogLanguageIds.Undetermined });
        _repository.Setup(r => r.GetCopyByBarcodeAsync("BC-99", It.IsAny<CancellationToken>()))
            .ReturnsAsync((BookCopy?)null);
        BookCopy? captured = null;
        _repository.Setup(r => r.AddCopyAsync(It.IsAny<BookCopy>(), It.IsAny<CancellationToken>()))
            .Callback<BookCopy, CancellationToken>((c, _) => captured = c)
            .Returns(Task.CompletedTask);
        _repository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var dto = await _sut.AddCopyAsync(bookId, new CreateBookCopyRequest { Barcode = " BC-99 " });

        Assert.NotNull(captured);
        Assert.Equal(bookId, captured.BookId);
        Assert.Equal("BC-99", captured.Barcode);
        Assert.Equal(captured.Id, dto.Id);
    }

    [Fact]
    public async Task DeleteAsync_WhenBookHasLoanHistory_ThrowsConflict()
    {
        var bookId = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Book { Id = bookId, Title = "T", Isbn = "1", LanguageId = CatalogLanguageIds.Undetermined });
        _loanRepository.Setup(r => r.HasLoansForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _sut.DeleteAsync(bookId));

        Assert.Contains("loan history", ex.Message);
        _repository.Verify(r => r.Remove(It.IsAny<Book>()), Times.Never);
        _reservationRepository.Verify(
            r => r.RemoveCounterIfExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WhenBookHasReservationHistory_ThrowsConflict()
    {
        var bookId = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Book { Id = bookId, Title = "T", Isbn = "1", LanguageId = CatalogLanguageIds.Undetermined });
        _reservationRepository.Setup(r => r.HasReservationsForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _sut.DeleteAsync(bookId));

        Assert.Equal(ReservationMessages.BookHasReservationHistory, ex.Message);
        _repository.Verify(r => r.Remove(It.IsAny<Book>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WhenCopyHasReservationHistory_ThrowsConflict()
    {
        var bookId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var book = new Book { Id = bookId, Title = "T", Isbn = "1", LanguageId = CatalogLanguageIds.Undetermined };
        book.Copies.Add(new BookCopy { Id = copyId, BookId = bookId, Barcode = "C-1" });
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>())).ReturnsAsync(book);
        _reservationRepository.Setup(r => r.HasReservationsForBookCopyAsync(copyId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _sut.DeleteAsync(bookId));

        Assert.Equal(ReservationMessages.BookCopyHasReservationHistory, ex.Message);
        _repository.Verify(r => r.Remove(It.IsAny<Book>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WhenNoHistory_RemovesCounterThenBook()
    {
        var bookId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var book = new Book { Id = bookId, Title = "T", Isbn = "1", LanguageId = CatalogLanguageIds.Undetermined };
        book.Copies.Add(new BookCopy { Id = copyId, BookId = bookId, Barcode = "C-1" });
        _repository.Setup(r => r.GetByIdAsync(bookId, It.IsAny<CancellationToken>())).ReturnsAsync(book);
        _repository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        await _sut.DeleteAsync(bookId);

        _reservationRepository.Verify(r => r.RemoveCounterIfExistsAsync(bookId, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.RemoveCopy(It.Is<BookCopy>(c => c.Id == copyId)), Times.Once);
        _repository.Verify(r => r.Remove(book), Times.Once);
    }
}