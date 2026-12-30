using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Moq;

namespace Libravoxen.UnitTests.Members;

public class MemberServicePaginationTests
{
    private readonly Mock<IMemberRepository> _repository = new();
    private readonly MemberService _sut;

    public MemberServicePaginationTests()
    {
        _sut = new MemberService(
            _repository.Object,
            new Mock<IReservationRepository>().Object,
            new Mock<IReservationAllocationService>().Object,
            new Mock<ILibravoxenTransactionCoordinator>().Object,
            new Mock<IReservationCreateGate>().Object,
            TimeProvider.System);
    }

    [Fact]
    public async Task ListAsync_MapsMembersAndTotalCount()
    {
        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNumber = "M1",
            FirstName = "A",
            LastName = "B",
            Email = "a@b.com",
            IsActive = true,
            JoinedAtUtc = DateTime.UtcNow
        };
        _repository.Setup(r => r.ListAsync(0, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedList<Member>(new[] { member }, 1));

        var result = await _sut.ListAsync(1, 20);

        Assert.Single(result.Items);
        Assert.Equal("M1", result.Items[0].MemberNumber);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
    }

    [Fact]
    public async Task ListAsync_WhenPageSizeAboveMax_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.ListAsync(1, 101));
    }
}