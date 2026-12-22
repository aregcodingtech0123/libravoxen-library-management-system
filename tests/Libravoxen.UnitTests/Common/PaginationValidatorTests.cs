using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.UnitTests.Common;

public class PaginationValidatorTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WhenPageInvalid_ThrowsValidation(int page)
    {
        var ex = Assert.Throws<ValidationException>(() => PaginationValidator.Validate(page, 20));
        Assert.Contains("page", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(-5)]
    public void Validate_WhenPageSizeInvalid_ThrowsValidation(int pageSize)
    {
        var ex = Assert.Throws<ValidationException>(() => PaginationValidator.Validate(1, pageSize));
        Assert.Contains("pageSize", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalculateSkip_FirstPage_ReturnsZero()
    {
        Assert.Equal(0, PaginationValidator.CalculateSkip(1, 20));
    }

    [Fact]
    public void CalculateSkip_SecondPage_ReturnsPageSize()
    {
        Assert.Equal(20, PaginationValidator.CalculateSkip(2, 20));
    }

    [Fact]
    public void CalculateSkip_WhenOffsetOverflowsIntMax_ThrowsValidation()
    {
        Assert.Throws<ValidationException>(() => PaginationValidator.CalculateSkip(int.MaxValue, 100));
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(145, 20, 8)]
    public void CalculateTotalPages_ReturnsExpected(int totalCount, int pageSize, int expectedTotalPages)
    {
        Assert.Equal(expectedTotalPages, PaginationValidator.CalculateTotalPages(totalCount, pageSize));
    }

    [Fact]
    public void Create_BuildsPagedResultMetadata()
    {
        var result = PaginationValidator.Create(
            new[] { "a", "b" },
            page: 2,
            pageSize: 10,
            totalCount: 15);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(15, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
    }
}