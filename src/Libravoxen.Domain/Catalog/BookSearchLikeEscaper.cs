namespace Libravoxen.Domain.Catalog;

public static class BookSearchLikeEscaper
{
    public static string Escape(string input) =>
        input.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}