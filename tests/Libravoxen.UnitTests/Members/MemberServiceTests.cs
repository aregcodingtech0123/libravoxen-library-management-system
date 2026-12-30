using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Members.Dtos;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.UnitTests.Support;
using Moq;

namespace Libravoxen.UnitTests.Members;

public class MemberServiceTests
{
    private readonly Mock<IMemberRepository> _repository = new();
    private readonly Mock<IReservationRepository> _reservations = new();
    private readonly Mock<IReservationAllocationService> _allocation = new();
    private readonly Mock<ILibravoxenTransactionCoordinator> _coordinator = new();
    private readonly Mock<IReservationCreateGate> _createGate = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 30, 16, 0, 0, TimeSpan.Zero));
    private readonly MemberService _sut;

    public MemberServiceTests()
    {
        _createGate.Setup(g => g.WaitBeforeMemberLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _coordinator
            .Setup(c => c.ExecuteWithTransientRetryAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<Func<CancellationToken, Task>?>(),
                true,
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task> action,
                Func<CancellationToken, Task>? _,
                bool _,
                CancellationToken ct) => action(ct));
        _sut = new MemberService(
            _repository.Object,
            _reservations.Object,
            _allocation.Object,
            _coordinator.Object,
            _createGate.Object,
            _time);
    }

    [Fact]
    public async Task CreateAsync_WhenValid_PersistsNormalizedEmailAndMemberNumber()
    {
        _repository.Setup(r => r.GetByMemberNumberAsync("M-1", It.IsAny<CancellationToken>())).ReturnsAsync((Member?)null);
        _repository.Setup(r => r.GetByEmailAsync("user@example.com", It.IsAny<CancellationToken>())).ReturnsAsync((Member?)null);
        Member? captured = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Member>(), It.IsAny<CancellationToken>()))
            .Callback<Member, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);
        _repository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await _sut.CreateAsync(new CreateMemberRequest
        {
            MemberNumber = " M-1 ",
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = " User@Example.COM "
        });

        Assert.NotNull(captured);
        Assert.Equal("M-1", captured.MemberNumber);
        Assert.Equal("user@example.com", captured.Email);
        Assert.True(captured.IsActive);
        Assert.Equal(captured.Id, result.Id);
    }

    [Fact]
    public async Task CreateAsync_WhenMemberNumberExists_ThrowsConflict()
    {
        _repository.Setup(r => r.GetByMemberNumberAsync("M-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = Guid.NewGuid(),
                MemberNumber = "M-1",
                FirstName = "A",
                LastName = "B",
                Email = "a@b.com",
                JoinedAtUtc = DateTime.UtcNow
            });

        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(new CreateMemberRequest
        {
            MemberNumber = "M-1",
            FirstName = "X",
            LastName = "Y",
            Email = "x@y.com"
        }));
    }

    [Fact]
    public async Task CreateAsync_WhenEmailExists_ThrowsConflict()
    {
        _repository.Setup(r => r.GetByMemberNumberAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Member?)null);
        _repository.Setup(r => r.GetByEmailAsync("dup@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = Guid.NewGuid(),
                MemberNumber = "M-2",
                FirstName = "A",
                LastName = "B",
                Email = "dup@example.com",
                JoinedAtUtc = DateTime.UtcNow
            });

        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(new CreateMemberRequest
        {
            MemberNumber = "M-99",
            FirstName = "X",
            LastName = "Y",
            Email = "dup@example.com"
        }));
    }

    [Fact]
    public async Task CreateAsync_WhenEmailInvalid_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(new CreateMemberRequest
        {
            MemberNumber = "M-1",
            FirstName = "X",
            LastName = "Y",
            Email = "not-an-email"
        }));
    }

    [Fact]
    public async Task DeactivateAsync_SetsIsActiveFalse()
    {
        var id = Guid.NewGuid();
        var member = new Member
        {
            Id = id,
            MemberNumber = "M-1",
            FirstName = "A",
            LastName = "B",
            Email = "a@b.com",
            IsActive = true,
            JoinedAtUtc = DateTime.UtcNow
        };
        _repository.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        _repository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _repository.Setup(r => r.AcquireMemberLockAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _reservations.Setup(r => r.CancelAllActiveInCurrentTransactionAsync(
                id, _time.UtcNow.UtcDateTime, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await _sut.DeactivateAsync(id);

        Assert.False(member.IsActive);
        _repository.Verify(r => r.Update(member), Times.Once);
        _repository.Verify(r => r.AcquireMemberLockAsync(id, It.IsAny<CancellationToken>()), Times.Once);
        _allocation.Verify(
            a => a.TryPromoteAvailableCopiesAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTime>(),
                It.IsAny<IReadOnlyCollection<Guid>?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeactivateAsync_WhenAlreadyInactive_DoesNotUpdate()
    {
        var id = Guid.NewGuid();
        var member = new Member
        {
            Id = id,
            MemberNumber = "M-1",
            FirstName = "A",
            LastName = "B",
            Email = "a@b.com",
            IsActive = false,
            JoinedAtUtc = DateTime.UtcNow
        };
        _repository.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(member);

        _repository.Setup(r => r.AcquireMemberLockAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.DeactivateAsync(id);

        _repository.Verify(r => r.Update(It.IsAny<Member>()), Times.Never);
        _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _reservations.Verify(
            r => r.CancelAllActiveInCurrentTransactionAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeactivateAsync_WhenReadyHoldsExist_CancelsThenPromotesReleasedCopies()
    {
        var id = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var member = new Member
        {
            Id = id,
            MemberNumber = "M-1",
            FirstName = "A",
            LastName = "B",
            Email = "a@b.com",
            IsActive = true,
            JoinedAtUtc = DateTime.UtcNow
        };
        _repository.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        _repository.Setup(r => r.AcquireMemberLockAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _repository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _reservations.Setup(r => r.CancelAllActiveInCurrentTransactionAsync(
                id, _time.UtcNow.UtcDateTime, It.IsAny<CancellationToken>()))
            .ReturnsAsync([(bookId, copyId)]);
        _allocation.Setup(a => a.TryPromoteAvailableCopiesAsync(
                bookId,
                _time.UtcNow.UtcDateTime,
                It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == copyId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        await _sut.DeactivateAsync(id);

        Assert.False(member.IsActive);
        _allocation.VerifyAll();
        _reservations.Verify(
            r => r.CancelAllActiveForMemberAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}