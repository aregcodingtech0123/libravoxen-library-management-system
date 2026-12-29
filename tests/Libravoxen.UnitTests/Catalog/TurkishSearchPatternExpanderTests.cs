using Libravoxen.Domain.Catalog;

namespace Libravoxen.UnitTests.Catalog;

public class TurkishSearchPatternExpanderTests
{
    [Fact]
    public void LikePatterns_TurkishDottedI_Expands() =>
        Assert.True(TurkishSearchPatternExpander.LikePatterns("İ").Count >= 2);

    [Fact]
    public void BasicLikePatterns_AddsAsciiTurkishHeuristicsForLatinI()
    {
        var patterns = TurkishSearchPatternExpander.BasicLikePatterns("istanbul");
        Assert.Contains(patterns, p => p.Contains("İstanbul", StringComparison.Ordinal));
    }

    [Fact]
    public void LikePatterns_WrapsWithLikeWildcards() =>
        Assert.All(TurkishSearchPatternExpander.LikePatterns("ş"), p => Assert.StartsWith("%", p));
}