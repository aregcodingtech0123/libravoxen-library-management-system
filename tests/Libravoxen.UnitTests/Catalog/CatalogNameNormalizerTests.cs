using Libravoxen.Domain.Catalog;

namespace Libravoxen.UnitTests.Catalog;

public class CatalogNameNormalizerTests
{
    [Theory]
    [InlineData("  Orhan   Pamuk  ", "ORHAN PAMUK")]
    [InlineData("İlber Ortaylı", "ILBER ORTAYLI")]
    [InlineData("ıstanbul", "ISTANBUL")]
    public void Normalize_CollapsesWhitespaceAndTurkishLetters(string input, string expected) =>
        Assert.Equal(expected, CatalogNameNormalizer.Normalize(input));

    [Theory]
    [InlineData("Alice, Bob", true)]
    [InlineData("Foo and Bar", true)]
    [InlineData("Foo & Bar", true)]
    [InlineData("Single Author", false)]
    public void RequiresAuthorReview_DetectsAmbiguousLegacyStrings(string input, bool expected) =>
        Assert.Equal(expected, CatalogNameNormalizer.RequiresAuthorReview(input));
}