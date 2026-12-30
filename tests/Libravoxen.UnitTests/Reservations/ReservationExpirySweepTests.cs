using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.UnitTests.Support;
using Moq;

namespace Libravoxen.UnitTests.Reservations;

public class ReservationExpirySweepTests
{
    private readonly Mock<IReservationRepository> _reservations = new();
    private readonly Mock<IReservationAllocationService> _allocation = new();
    private readonly Mock<IMemberRepository> _members = new();
    private readonly Mock<IBookRepository> _books = new();
    private readonly Mock<ILibravoxenTransactionCoordinator> _coordinator = new();
    private readonly Mock<IReservationCreateGate> _createGate = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly ReservationService _sut;
    private readonly Guid _staffId = Guid.NewGuid();

    public ReservationExpirySweepTests()
    {
        _coordinator
            .Setup(c => c.ExecuteWithTransientRetryAsync(
                It.IsAny<Func<CancellationToken, Task<ExpirySweepResultDto>>>(),
                It.IsAny<Func<CancellationToken, Task>?>(),
                true,
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task<ExpirySweepResultDto>> action,
                Func<CancellationToken, Task>? _,
                bool _,
                CancellationToken ct) => action(ct));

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
    public async Task ExpireOverdueAsync_UsesProviderUtcNowAndStaffActor()
    {
        var bookA = Guid.NewGuid();
        var bookB = Guid.NewGuid();
        var copyA = Guid.NewGuid();
        var copyB = Guid.NewGuid();
        _reservations.Setup(r => r.ExpireOverdueInCurrentTransactionAsync(
                _staffId,
                _time.UtcNow.UtcDateTime,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([(bookA, copyA), (bookA, Guid.NewGuid()), (bookB, copyB)]);
        _allocation.Setup(a => a.TryPromoteAvailableCopiesAsync(
                bookA,
                _time.UtcNow.UtcDateTime,
                It.IsAny<IReadOnlyCollection<Guid>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _allocation.Setup(a => a.TryPromoteAvailableCopiesAsync(
                bookB,
                _time.UtcNow.UtcDateTime,
                It.IsAny<IReadOnlyCollection<Guid>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await _sut.ExpireOverdueAsync(_staffId);

        Assert.Equal(3, result.ExpiredCount);
        Assert.Equal(2, result.PromotedCount);
        Assert.Equal(_time.UtcNow.UtcDateTime, result.ProcessedAtUtc);
        _allocation.Verify(
            a => a.TryPromoteAvailableCopiesAsync(
                bookA, It.IsAny<DateTime>(), It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _allocation.Verify(
            a => a.TryPromoteAvailableCopiesAsync(
                bookB, It.IsAny<DateTime>(), It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ExpireOverdueAsync_WhenNoneOverdue_ReturnsZeroAndDoesNotPromote()
    {
        _reservations.Setup(r => r.ExpireOverdueInCurrentTransactionAsync(
                _staffId,
                _time.UtcNow.UtcDateTime,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _sut.ExpireOverdueAsync(_staffId);

        Assert.Equal(0, result.ExpiredCount);
        Assert.Equal(0, result.PromotedCount);
        _allocation.Verify(
            a => a.TryPromoteAvailableCopiesAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTime>(),
                It.IsAny<IReadOnlyCollection<Guid>?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ExpireOverdueAsync_AfterSetUtcNow_PassesAdvancedTimestamp()
    {
        var later = new DateTimeOffset(2026, 12, 31, 0, 0, 1, TimeSpan.Zero);
        _time.SetUtcNow(later);
        _reservations.Setup(r => r.ExpireOverdueInCurrentTransactionAsync(
                _staffId,
                later.UtcDateTime,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _sut.ExpireOverdueAsync(_staffId);

        Assert.Equal(later.UtcDateTime, result.ProcessedAtUtc);
        _reservations.Verify(
            r => r.ExpireOverdueInCurrentTransactionAsync(_staffId, later.UtcDateTime, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
