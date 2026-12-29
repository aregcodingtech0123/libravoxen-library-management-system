using System.Globalization;

namespace Libravoxen.Domain.Catalog;

/// <summary>
/// Expands LIKE patterns for SQLite title search where Turkish_CI collation is unavailable (M9.1 §14).
/// </summary>
public static class TurkishSearchPatternExpander
{
    private static readonly Dictionary<char, char[]> AlternateMap = new()
    {
        ['İ'] = ['İ', 'i', 'I', 'ı'],
        ['ı'] = ['İ', 'i', 'I', 'ı'],
        ['Ç'] = ['Ç', 'ç'],
        ['ç'] = ['Ç', 'ç'],
        ['Ğ'] = ['Ğ', 'ğ'],
        ['ğ'] = ['Ğ', 'ğ'],
        ['Ö'] = ['Ö', 'ö'],
        ['ö'] = ['Ö', 'ö'],
        ['Ş'] = ['Ş', 'ş'],
        ['ş'] = ['Ş', 'ş'],
        ['Ü'] = ['Ü', 'ü'],
        ['ü'] = ['Ü', 'ü'],
    };

    public static bool RequiresVariantExpansion(string searchTerm) =>
        searchTerm.Any(c => AlternateMap.ContainsKey(c));

    public static IReadOnlyList<string> BasicLikePatterns(string searchTerm)
    {
        if (string.IsNullOrEmpty(searchTerm))
        {
            return [];
        }

        var variants = new HashSet<string>(StringComparer.Ordinal) { searchTerm };
        foreach (var hint in AsciiTurkishHeuristicVariants(searchTerm))
        {
            variants.Add(hint);
        }

        return variants.Select(v => $"%{BookSearchLikeEscaper.Escape(v)}%").ToList();
    }

    /// <summary>Builds case-variant LIKE patterns (%term%), capped to avoid combinatorial explosion.</summary>
    public static IReadOnlyList<string> LikePatterns(string searchTerm, int maxPatterns = 16)
    {
        if (string.IsNullOrEmpty(searchTerm))
        {
            return [];
        }

        var variants = new HashSet<string>(StringComparer.Ordinal) { searchTerm };
        foreach (var hint in AsciiTurkishHeuristicVariants(searchTerm))
        {
            variants.Add(hint);
        }

        IReadOnlyList<string> current = [searchTerm];
        foreach (var ch in searchTerm)
        {
            if (!AlternateMap.TryGetValue(ch, out var alternates))
            {
                var linear = new List<string>();
                foreach (var prefix in current)
                {
                    linear.Add(prefix + ch);
                }

                current = linear;
                continue;
            }

            var next = new List<string>();
            foreach (var prefix in current)
            {
                foreach (var alt in alternates)
                {
                    next.Add(prefix + alt);
                    if (next.Count >= maxPatterns)
                    {
                        break;
                    }
                }

                if (next.Count >= maxPatterns)
                {
                    break;
                }
            }

            current = next;
        }

        foreach (var variant in current)
        {
            variants.Add(variant);
        }

        foreach (var variant in variants.ToList())
        {
            variants.Add(ToTurkishTitleCase(variant));
        }

        return variants
            .Take(maxPatterns)
            .Select(v => $"%{BookSearchLikeEscaper.Escape(v)}%")
            .ToList();
    }

    private static string ToTurkishTitleCase(string value)
    {
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        return culture.TextInfo.ToTitleCase(value.ToLower(culture));
    }

    private static IEnumerable<string> AsciiTurkishHeuristicVariants(string searchTerm)
    {
        if (searchTerm.Contains('i', StringComparison.Ordinal))
        {
            yield return searchTerm.Replace("i", "İ", StringComparison.Ordinal);
            yield return searchTerm.Replace("i", "ı", StringComparison.Ordinal);
        }

        if (searchTerm.Contains('I', StringComparison.Ordinal))
        {
            yield return searchTerm.Replace("I", "İ", StringComparison.Ordinal);
            yield return searchTerm.Replace("I", "ı", StringComparison.Ordinal);
        }
    }
}