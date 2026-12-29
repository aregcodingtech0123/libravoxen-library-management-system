using Libravoxen.Domain.Catalog;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Libravoxen.Infrastructure.Migrations.Catalog;

/// <summary>Data backfill steps for AddCatalogFoundation migrations (SQL Server and SQLite).</summary>
internal static class CatalogFoundationDataMigrations
{
    private static string SqliteNormalizeSql(string authorColumnSql) =>
        $"UPPER(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(COALESCE({authorColumnSql}, ''))), 'ı', 'I'), 'İ', 'I'), 'i', 'I'))";

    public static void ApplyLegacyAuthorAndLanguageBackfill(MigrationBuilder migrationBuilder, bool isSqlite)
    {
        var und = CatalogLanguageIds.Undetermined;

        migrationBuilder.Sql("""
            UPDATE Books
            SET LegacyAuthor = Author
            WHERE LegacyAuthor IS NULL;
            """);

        migrationBuilder.Sql($"""
            UPDATE Books
            SET LanguageId = '{und}'
            WHERE LanguageId IS NULL OR LanguageId = '00000000-0000-0000-0000-000000000000';
            """);

        migrationBuilder.Sql("""
            UPDATE Books
            SET BibliographicIncomplete = 1,
                RequiresAuthorReview = 1
            WHERE LTRIM(RTRIM(Author)) = '';
            """);

        if (isSqlite)
        {
            migrationBuilder.Sql($$"""
                UPDATE Books
                SET RequiresAuthorReview = 1
                WHERE BibliographicIncomplete = 0
                  AND (
                    INSTR(Author, ',') > 0
                    OR INSTR(Author, '&') > 0
                    OR INSTR(Author, ';') > 0
                    OR INSTR(LOWER(Author), ' and ') > 0
                  );
                """);

            var sqliteNorm = SqliteNormalizeSql("Author");
            var sqliteNormB = SqliteNormalizeSql("b.Author");
            migrationBuilder.Sql($"""
                INSERT INTO Authors (Id, DisplayName, NormalizedName)
                SELECT
                    lower(
                        hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' ||
                        substr(hex(randomblob(2)), 2) || '-' ||
                        substr('89ab', abs(random()) % 4 + 1, 1) || substr(hex(randomblob(2)), 2) || '-' ||
                        hex(randomblob(6))),
                    MIN(LTRIM(RTRIM(Author))),
                    {sqliteNorm}
                FROM Books
                WHERE BibliographicIncomplete = 0
                GROUP BY {sqliteNorm};
                """);

            migrationBuilder.Sql($"""
                INSERT INTO BookAuthors (BookId, AuthorId, AuthorOrder)
                SELECT
                    b.Id,
                    a.Id,
                    1
                FROM Books b
                INNER JOIN Authors a
                    ON a.NormalizedName = ({sqliteNormB})
                WHERE b.BibliographicIncomplete = 0
                  AND NOT EXISTS (
                    SELECT 1 FROM BookAuthors ba WHERE ba.BookId = b.Id AND ba.AuthorOrder = 1
                  );
                """);
        }
        else
        {
            CreateSqlServerNormalizeFunction(migrationBuilder);

            migrationBuilder.Sql("""
                UPDATE Books
                SET RequiresAuthorReview = 1
                WHERE BibliographicIncomplete = 0
                  AND (
                    Author LIKE N'%,%'
                    OR Author LIKE N'%&%'
                    OR Author LIKE N'%;%'
                    OR CHARINDEX(N' and ', LOWER(Author)) > 0
                  );
                """);

            migrationBuilder.Sql("""
                INSERT INTO Authors (Id, DisplayName, NormalizedName)
                SELECT NEWID(), grouped.DisplayName, grouped.NormalizedName
                FROM (
                    SELECT
                        MIN(LTRIM(RTRIM(b.Author))) AS DisplayName,
                        dbo.LibravoxenNormalizeCatalogName(b.Author) AS NormalizedName
                    FROM Books b
                    WHERE b.BibliographicIncomplete = 0
                    GROUP BY dbo.LibravoxenNormalizeCatalogName(b.Author)
                ) AS grouped
                WHERE NOT EXISTS (
                    SELECT 1 FROM Authors a WHERE a.NormalizedName = grouped.NormalizedName
                );
                """);

            migrationBuilder.Sql("""
                INSERT INTO BookAuthors (BookId, AuthorId, AuthorOrder)
                SELECT b.Id, a.Id, 1
                FROM Books b
                INNER JOIN Authors a
                    ON a.NormalizedName = dbo.LibravoxenNormalizeCatalogName(b.Author)
                WHERE b.BibliographicIncomplete = 0
                  AND NOT EXISTS (
                    SELECT 1 FROM BookAuthors ba WHERE ba.BookId = b.Id AND ba.AuthorOrder = 1
                  );
                """);

            DropSqlServerNormalizeFunction(migrationBuilder);
        }
    }

    private static void CreateSqlServerNormalizeFunction(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE OR ALTER FUNCTION dbo.LibravoxenNormalizeCatalogName(@input NVARCHAR(300))
            RETURNS NVARCHAR(300)
            WITH SCHEMABINDING
            AS
            BEGIN
                DECLARE @result NVARCHAR(300) = LTRIM(RTRIM(COALESCE(@input, N'')));
                WHILE CHARINDEX(N'  ', @result) > 0
                    SET @result = REPLACE(@result, N'  ', N' ');
                SET @result = REPLACE(@result, N'ı', N'I');
                SET @result = REPLACE(@result, N'İ', N'I');
                SET @result = REPLACE(@result, N'i', N'I');
                RETURN UPPER(@result);
            END;
            """);
    }

    private static void DropSqlServerNormalizeFunction(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS dbo.LibravoxenNormalizeCatalogName;");
    }
}