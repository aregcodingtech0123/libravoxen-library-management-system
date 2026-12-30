using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.UnitTests.Support;
using Moq;

namespace Libravoxen.UnitTests.Reservations;

public class ReservationServiceTests
{
    private readonly Mock<IReservationRepository> _reservations = new();
    private readonly Mock<IReservationAllocationService> _allocation = new();
    private readonly Mock<IMemberRepository> _members = new();
    private readonly Mock<IBookRepository> _books = new();
    private readonly Mock<ILibravoxenTransactionCoordinator> _coordinator = new();
    private readonly Mock<IReservationCreateGate> _createGate = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero));
    private readonly ReservationService _sut;
    private readonly Guid _staffId = Guid.NewGuid();

    public ReservationServiceTests()
    {
        _createGate.Setup(g => g.WaitBeforeMemberLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        SetupCoordinatorPassthrough();
        _sut = new ReservationService(
            _reservations.Object,
            _allocation.Object,
            _members.Object,
            _books.Object,
            _coordinator.Object,
            _createGate.Object,
            _time);
    }

    [Fact]
    public async Task CreateAsync_WhenMemberMissing_ThrowsNotFound()
    {
        _members.Setup(m => m.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Member?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.CreateAsync(new CreateStaffReservationRequest(Guid.NewGuid(), Guid.NewGuid()), _staffId));
    }

    [Fact]
    public async Task CreateAsync_WhenMemberInactive_ThrowsConflict_WithoutCreating()
    {
        var memberId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        _members.Setup(m => m.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewMember(memberId, isActive: false));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CreateAsync(new CreateStaffReservationRequest(memberId, bookId), _staffId));

        Assert.Equal(ReservationMessages.InactiveMember, ex.Message);
        _reservations.Verify(
            r => r.CreatePendingInCurrentTransactionAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _reservations.Verify(
            r => r.CreatePendingReservationAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenBookHasZeroCopies_ThrowsConflict_WithoutCreating()
    {
        var memberId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        _members.Setup(m => m.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewMember(memberId, isActive: true));
        _books.Setup(b => b.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Book { Id = bookId, Title = "Empty", Isbn = "1", Copies = [] });

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CreateAsync(new CreateStaffReservationRequest(memberId, bookId), _staffId));

        Assert.Equal(ReservationMessages.ZeroCopyBook, ex.Message);
        _reservations.Verify(
            r => r.CreatePendingInCurrentTransactionAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenBookMissing_ThrowsNotFound()
    {
        var memberId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        _members.Setup(m => m.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewMember(memberId, isActive: true));
        _books.Setup(b => b.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Book?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.CreateAsync(new CreateStaffReservationRequest(memberId, bookId), _staffId));
    }

    [Fact]
    public async Task CreateAsync_InsertsPendingThenPromotesWithStaffActor()
    {
        var memberId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var created = NewReservation(memberId, bookId, ReservationStatus.Pending, ticket: 4);
        created.CreatedByUserId = _staffId;
        var promoted = NewReservation(memberId, bookId, ReservationStatus.ReadyForPickup, ticket: 4);
        promoted.Id = created.Id;
        promoted.CreatedByUserId = _staffId;
        promoted.BookCopyId = Guid.NewGuid();
        promoted.AssignedBookCopyId = promoted.BookCopyId;

        _members.Setup(m => m.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewMember(memberId, isActive: true));
        _books.Setup(b => b.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewBookWithCopy(bookId));
        _reservations.Setup(r => r.CreatePendingInCurrentTransactionAsync(
                memberId, bookId, _staffId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);
        _allocation.Setup(a => a.TryPromoteAvailableCopiesAsync(
                bookId, _time.UtcNow.UtcDateTime, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _reservations.Setup(r => r.GetByIdAsync(created.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(promoted);

        var dto = await _sut.CreateAsync(new CreateStaffReservationRequest(memberId, bookId), _staffId);

        Assert.Equal(ReservationStatus.ReadyForPickup, dto.Status);
        Assert.Equal(_staffId, dto.CreatedByUserId);
        Assert.Equal(created.Id, dto.Id);
        _reservations.Verify(
            r => r.CreatePendingReservationAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _coordinator.Verify(
            c => c.ExecuteWithTransientRetryAsync(
                It.IsAny<Func<CancellationToken, Task<ReservationDto>>>(),
                It.IsAny<Func<CancellationToken, Task>?>(),
                true,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WhenEmptyStaffUserId_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _sut.CreateAsync(new CreateStaffReservationRequest(Guid.NewGuid(), Guid.NewGuid()), Guid.Empty));
    }

    [Fact]
    public async Task CreateAsync_WhenPromotionFails_DoesNotSwallowException()
    {
        var memberId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var created = NewReservation(memberId, bookId, ReservationStatus.Pending, ticket: 1);
        _members.Setup(m => m.GetByIdAsync(memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewMember(memberId, isActive: true));
        _books.Setup(b => b.GetByIdAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewBookWithCopy(bookId));
        _reservations.Setup(r => r.CreatePendingInCurrentTransactionAsync(
                memberId, bookId, _staffId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);
        _allocation.Setup(a => a.TryPromoteAvailableCopiesAsync(
                bookId, It.IsAny<DateTime>(), null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Simulated promotion failure."));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.CreateAsync(new CreateStaffReservationRequest(memberId, bookId), _staffId));
    }

    [Fact]
    public async Task ListAsync_ComputesPendingQueuePosition_AndLeavesReadyUnranked()
    {
        var bookId = Guid.NewGuid();
        var pending = NewReservation(Guid.NewGuid(), bookId, ReservationStatus.Pending, ticket: 7);
        var ready = NewReservation(Guid.NewGuid(), bookId, ReservationStatus.ReadyForPickup, ticket: 3);
        ready.BookCopyId = Guid.NewGuid();
        ready.AssignedBookCopyId = ready.BookCopyId;
        _reservations.Setup(r => r.ListAsync(
                It.IsAny<ReservationListFilter>(), 0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedList<Reservation>([pending, ready], 2));
        _reservations.Setup(r => r.CountLowerPendingTicketsAsync(bookId, 7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var result = await _sut.ListAsync(new ReservationListFilter(BookId: bookId), 1, 20);

        Assert.Equal(3, result.Items[0].QueuePosition);
        Assert.Equal(7, result.Items[0].QueueTicket);
        Assert.Null(result.Items[1].QueuePosition);
        Assert.Equal(3, result.Items[1].QueueTicket);
    }

    [Fact]
    public async Task CancelAsync_WhenAlreadyCancelled_IsIdempotent_WithoutPromotion()
    {
        var cancelled = NewReservation(Guid.NewGuid(), Guid.NewGuid(), ReservationStatus.Cancelled, ticket: 1);
        cancelled.CancelledAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        cancelled.CancelledBy = ReservationTransitionValidator.StaffActor;
        cancelled.CancelledByUserId = Guid.NewGuid();
        cancelled.CancellationReason = "original";
        cancelled.AssignedBookCopyId = Guid.NewGuid();
        _reservations.Setup(r => r.GetByIdAsync(cancelled.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cancelled);

        var dto = await _sut.CancelAsync(
            cancelled.Id,
            new CancelReservationRequest("later reason"),
            _staffId);

        Assert.Equal("original", dto.CancellationReason);
        Assert.Equal(cancelled.CancelledByUserId, dto.CancelledByUserId);
        Assert.Equal(cancelled.CancelledAtUtc, dto.CancelledAtUtc);
        _reservations.Verify(
            r => r.CancelInCurrentTransactionAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        _allocation.Verify(
            a => a.TryPromoteAvailableCopiesAsync(
                It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CancelAsync_WhenExpired_ThrowsConflict()
    {
        var expired = NewReservation(Guid.NewGuid(), Guid.NewGuid(), ReservationStatus.Expired, ticket: 1);
        expired.ExpiredAtUtc = DateTime.UtcNow;
        _reservations.Setup(r => r.GetByIdAsync(expired.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expired);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CancelAsync(expired.Id, new CancelReservationRequest("too late"), _staffId));
        Assert.Equal(ReservationMessages.CannotCancelTerminalReservation, ex.Message);
    }

    [Fact]
    public async Task CancelAsync_WhenReasonBlank_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _sut.CancelAsync(Guid.NewGuid(), new CancelReservationRequest("  "), _staffId));
    }

    [Fact]
    public async Task CancelAsync_WhenReadyForPickup_CancelsThenPromotesReleasedCopy()
    {
        var copyId = Guid.NewGuid();
        var ready = NewReservation(Guid.NewGuid(), Guid.NewGuid(), ReservationStatus.ReadyForPickup, ticket: 1);
        ready.BookCopyId = copyId;
        ready.AssignedBookCopyId = copyId;
        var afterCancel = NewReservation(ready.MemberId, ready.BookId, ReservationStatus.Cancelled, ticket: 1);
        afterCancel.Id = ready.Id;
        afterCancel.AssignedBookCopyId = copyId;
        afterCancel.CancelledAtUtc = _time.UtcNow.UtcDateTime;
        afterCancel.CancelledBy = ReservationTransitionValidator.StaffActor;
        afterCancel.CancelledByUserId = _staffId;
        afterCancel.CancellationReason = "Patron requested";

        _reservations.SetupSequence(r => r.GetByIdAsync(ready.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ready)
            .ReturnsAsync(afterCancel);
        _reservations.Setup(r => r.CancelInCurrentTransactionAsync(
                ready.Id,
                ReservationTransitionValidator.StaffActor,
                _staffId,
                "Patron requested",
                _time.UtcNow.UtcDateTime,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(afterCancel);
        _allocation.Setup(a => a.TryPromoteAvailableCopiesAsync(
                ready.BookId,
                _time.UtcNow.UtcDateTime,
                It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == copyId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var dto = await _sut.CancelAsync(ready.Id, new CancelReservationRequest("Patron requested"), _staffId);

        Assert.Equal(ReservationStatus.Cancelled, dto.Status);
        Assert.Equal(_staffId, dto.CancelledByUserId);
        _allocation.VerifyAll();
    }

    [Fact]
    public async Task GetByIdAsync_WhenMissing_ThrowsNotFound()
    {
        _reservations.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Reservation?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetByIdAsync(Guid.NewGuid()));
    }

    private void SetupCoordinatorPassthrough()
    {
        _coordinator
            .Setup(c => c.ExecuteWithTransientRetryAsync(
                It.IsAny<Func<CancellationToken, Task<ReservationDto>>>(),
                It.IsAny<Func<CancellationToken, Task>?>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task<ReservationDto>> action,
                Func<CancellationToken, Task>? _,
                bool _,
                CancellationToken ct) => action(ct));

        _coordinator
            .Setup(c => c.ExecuteWithTransientRetryAsync(
                It.IsAny<Func<CancellationToken, Task<ExpirySweepResultDto>>>(),
                It.IsAny<Func<CancellationToken, Task>?>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task<ExpirySweepResultDto>> action,
                Func<CancellationToken, Task>? _,
                bool _,
                CancellationToken ct) => action(ct));
    }

    private static Member NewMember(Guid id, bool isActive) =>
        new()
        {
            Id = id,
            MemberNumber = "M-1",
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = "ada@example.com",
            IsActive = isActive
        };

    private static Book NewBookWithCopy(Guid bookId) =>
        new()
        {
            Id = bookId,
            Title = "Title",
            Isbn = "978",
            Copies = [new BookCopy { Id = Guid.NewGuid(), BookId = bookId, Barcode = "BC-1" }]
        };

    private static Reservation NewReservation(
        Guid memberId,
        Guid bookId,
        ReservationStatus status,
        long ticket)
    {
        var member = NewMember(memberId, isActive: true);
        return new Reservation
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            Member = member,
            BookId = bookId,
            Book = new Book { Id = bookId, Title = "Title", Isbn = "978" },
            Status = status,
            QueueTicket = ticket,
            ReservedAtUtc = DateTime.UtcNow,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = Guid.NewGuid()
        };
    }
}
