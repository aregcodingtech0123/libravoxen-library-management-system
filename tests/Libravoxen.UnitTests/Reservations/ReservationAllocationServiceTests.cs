using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Moq;

namespace Libravoxen.UnitTests.Reservations;

public class ReservationAllocationServiceTests
{
    private readonly Mock<IReservationRepository> _repository = new();
    private readonly Mock<ILibravoxenTransactionCoordinator> _coordinator = new();
    private readonly ReservationAllocationService _sut;

    public ReservationAllocationServiceTests()
    {
        _coordinator.Setup(c => c.HasActiveTransaction).Returns(true);
        _sut = new ReservationAllocationService(_repository.Object, _coordinator.Object);
    }

    [Fact]
    public async Task TryPromoteAvailableCopiesAsync_WithoutActiveTransaction_ThrowsInvalidOperationException()
    {
        _coordinator.Setup(c => c.HasActiveTransaction).Returns(false);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.TryPromoteAvailableCopiesAsync(Guid.NewGuid(), DateTime.UtcNow));
    }

    [Fact]
    public async Task TryPromoteAvailableCopiesAsync_PromotesInFifoQueueTicketOrder()
    {
        var bookId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var utcNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc);
        var first = NewPending(bookId, ticket: 5, isActiveMember: true);
        var second = NewPending(bookId, ticket: 6, isActiveMember: true);

        _repository.Setup(r => r.GetPendingQueueForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([first, second]);
        _repository.Setup(r => r.GetLendableCopyIdsForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([copyId]);

        var promoted = await _sut.TryPromoteAvailableCopiesAsync(bookId, utcNow);

        Assert.Equal(1, promoted);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(first, copyId, utcNow, It.IsAny<CancellationToken>()),
            Times.Once);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(second, It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TryPromoteAvailableCopiesAsync_SkipsIneligibleMembersAndPromotesNextEligible()
    {
        var bookId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var utcNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc);
        var inactive = NewPending(bookId, ticket: 1, isActiveMember: false);
        var eligible = NewPending(bookId, ticket: 2, isActiveMember: true);

        _repository.Setup(r => r.GetPendingQueueForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([inactive, eligible]);
        _repository.Setup(r => r.GetLendableCopyIdsForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([copyId]);

        var promoted = await _sut.TryPromoteAvailableCopiesAsync(bookId, utcNow);

        Assert.Equal(1, promoted);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(inactive, It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(eligible, copyId, utcNow, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TryPromoteAvailableCopiesAsync_PrefersPreferredCopiesAndPromotesMultiple()
    {
        var bookId = Guid.NewGuid();
        var copyA = Guid.NewGuid();
        var copyB = Guid.NewGuid();
        var utcNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc);
        var first = NewPending(bookId, ticket: 10, isActiveMember: true);
        var second = NewPending(bookId, ticket: 11, isActiveMember: true);
        var third = NewPending(bookId, ticket: 12, isActiveMember: true);

        _repository.Setup(r => r.GetPendingQueueForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([first, second, third]);
        _repository.Setup(r => r.GetLendableCopyIdsForBookAsync(bookId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([copyA, copyB]);

        var promoted = await _sut.TryPromoteAvailableCopiesAsync(
            bookId,
            utcNow,
            preferredCopyIds: [copyB]);

        Assert.Equal(2, promoted);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(first, copyB, utcNow, It.IsAny<CancellationToken>()),
            Times.Once);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(second, copyA, utcNow, It.IsAny<CancellationToken>()),
            Times.Once);
        _repository.Verify(
            r => r.PromoteInCurrentTransactionAsync(third, It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static Reservation NewPending(Guid bookId, long ticket, bool isActiveMember)
    {
        var memberId = Guid.NewGuid();
        return new Reservation
        {
            Id = Guid.NewGuid(),
            BookId = bookId,
            MemberId = memberId,
            Member = new Member
            {
                Id = memberId,
                MemberNumber = $"M-{ticket}",
                FirstName = "Test",
                LastName = "User",
                Email = $"m{ticket}@example.com",
                IsActive = isActiveMember
            },
            Status = ReservationStatus.Pending,
            QueueTicket = ticket,
            ReservedAtUtc = DateTime.UtcNow,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = Guid.NewGuid()
        };
    }
}
