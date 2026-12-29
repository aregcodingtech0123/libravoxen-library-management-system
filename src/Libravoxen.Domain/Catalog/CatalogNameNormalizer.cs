using System.Text;

namespace Libravoxen.Domain.Catalog;

/// <summary>
/// Provider-independent normalization for author/publisher deduplication keys (M9.1 §10.4).
/// </summary>
public static class CatalogNameNormalizer
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var collapsed = CollapseInternalWhitespace(value.Trim());
        var builder = new StringBuilder(collapsed.Length);
        foreach (var ch in collapsed)
        {
            builder.Append(NormalizeChar(ch));
        }

        return builder.ToString();
    }

    public static bool RequiresAuthorReview(string? legacyAuthorDisplay)
    {
        if (string.IsNullOrWhiteSpace(legacyAuthorDisplay))
        {
            return true;
        }

        var text = legacyAuthorDisplay;
        if (text.Contains(',', StringComparison.Ordinal))
        {
            return true;
        }

        if (text.Contains('&', StringComparison.Ordinal) || text.Contains(';', StringComparison.Ordinal))
        {
            return true;
        }

        return text.Contains(" and ", StringComparison.OrdinalIgnoreCase);
    }

    private static string CollapseInternalWhitespace(string value)
    {
        var builder = new StringBuilder(value.Length);
        var previousWasSpace = false;
        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!previousWasSpace)
                {
                    builder.Append(' ');
                    previousWasSpace = true;
                }
            }
            else
            {
                builder.Append(ch);
                previousWasSpace = false;
            }
        }

        return builder.ToString();
    }

    private static char NormalizeChar(char ch) =>
        ch switch
        {
            'ı' or 'İ' or 'i' or 'I' => 'I',
            _ when char.IsLetter(ch) => char.ToUpperInvariant(ch),
            _ => ch
        };
}