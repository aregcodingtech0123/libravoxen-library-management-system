using System.Text.RegularExpressions;

namespace Libravoxen.Api.Infrastructure;

public static partial class CorrelationId
{
    public const string HeaderName = "X-Correlation-ID";
    public const string HttpContextItemKey = "CorrelationId";
    public const int MaxLength = 128;

    [GeneratedRegex(@"^[a-zA-Z0-9._-]+$")]
    private static partial Regex SafeCharactersRegex();

    public static string? TryGetFromRequest(HttpRequest request)
    {
        if (!request.Headers.TryGetValue(HeaderName, out var values))
            return null;

        var value = values.ToString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
            return null;

        return SafeCharactersRegex().IsMatch(value) ? value : null;
    }

    public static string GetOrCreate(HttpContext context)
    {
        if (context.Items.TryGetValue(HttpContextItemKey, out var existing) && existing is string id && !string.IsNullOrEmpty(id))
            return id;

        var correlationId = Guid.NewGuid().ToString("N");
        context.Items[HttpContextItemKey] = correlationId;
        return correlationId;
    }

    public static string? Get(HttpContext context) =>
        context.Items.TryGetValue(HttpContextItemKey, out var value) && value is string id ? id : null;
}