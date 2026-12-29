using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;

namespace Libravoxen.UnitTests.Books;

public class BookSearchCriteriaValidatorTests
{
    [Theory]
    [InlineData("  hobbit  ", "hobbit")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public void NormalizeSearch_TrimsOrNulls(string input, string? expected) =>
        Assert.Equal(expected, BookSearchCriteriaValidator.NormalizeSearch(input));

    [Theory]
    [InlineData("available", BookAvailabilityFilter.Available)]
    [InlineData("Unavailable", BookAvailabilityFilter.Unavailable)]
    public void ParseAvailability_AcceptsKnownValues(string value, BookAvailabilityFilter expected) =>
        Assert.Equal(expected, BookSearchCriteriaValidator.ParseAvailability(value));

    [Fact]
    public void ParseAvailability_Unknown_ThrowsValidation() =>
        Assert.Throws<ValidationException>(() => BookSearchCriteriaValidator.ParseAvailability("maybe"));

    [Fact]
    public void Validate_ExactYearWithRange_ThrowsValidation()
    {
        var criteria = new BookSearchCriteria
        {
            PublicationYear = 2020,
            PublicationYearFrom = 2010
        };

        Assert.Throws<ValidationException>(() => BookSearchCriteriaValidator.Validate(criteria));
    }

    [Fact]
    public void Validate_FromGreaterThanTo_ThrowsValidation()
    {
        var criteria = new BookSearchCriteria
        {
            PublicationYearFrom = 2025,
            PublicationYearTo = 2020
        };

        Assert.Throws<ValidationException>(() => BookSearchCriteriaValidator.Validate(criteria));
    }
}