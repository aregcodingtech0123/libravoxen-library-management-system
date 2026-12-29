/*
  Libravoxen — non-destructive SQL Server database creation (TM1)

  Purpose:
    Create an empty database for Libravoxen development or QA SQL Server use.
    Does NOT drop databases, run migrations, or modify data in existing databases.

  Allowed catalog names (only):
    - LibravoxenDb   (Development — see LibravoxenDatabaseNames.DevelopmentSqlServerCatalog)
    - LibravoxenQaDb (QA SQL Server — see LibravoxenDatabaseNames.QaSqlServerCatalog)

  Usage (sqlcmd, integrated authentication example):
    sqlcmd -S ".\SQLEXPRESS" -E -i "scripts/sqlserver/Create-LibravoxenDatabase.sql" -v TargetCatalog="LibravoxenDb"

  Do not embed passwords in this script. Use -E (trusted) or secure secret injection for SQL authentication.
*/

SET NOCOUNT ON;

DECLARE @TargetCatalog sysname = $(TargetCatalog);

IF @TargetCatalog IS NULL OR LTRIM(RTRIM(@TargetCatalog)) = N''
BEGIN
    RAISERROR(N'TargetCatalog is required. Use sqlcmd -v TargetCatalog="LibravoxenDb" or "LibravoxenQaDb".', 16, 1);
    RETURN;
END;

SET @TargetCatalog = LTRIM(RTRIM(@TargetCatalog));

IF @TargetCatalog NOT IN (N'LibravoxenDb', N'LibravoxenQaDb')
BEGIN
    RAISERROR(
        N'Refusing to create catalog "%s". Only LibravoxenDb or LibravoxenQaDb are permitted.',
        16, 1,
        @TargetCatalog);
    RETURN;
END;

IF DB_ID(@TargetCatalog) IS NOT NULL
BEGIN
    PRINT N'Database [' + @TargetCatalog + N'] already exists. No action taken.';
    RETURN;
END;

DECLARE @Sql nvarchar(max) = N'CREATE DATABASE [' + REPLACE(@TargetCatalog, N']', N']]') + N'];';
EXEC sys.sp_executesql @Sql;

PRINT N'Created database [' + @TargetCatalog + N'].';
PRINT N'Next steps: start the API (Migrate on startup) or run dotnet ef database update against this catalog.';