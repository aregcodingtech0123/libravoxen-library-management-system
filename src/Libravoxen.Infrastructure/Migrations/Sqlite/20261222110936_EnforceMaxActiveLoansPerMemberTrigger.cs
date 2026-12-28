using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libravoxen.Infrastructure.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class EnforceMaxActiveLoansPerMemberTrigger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_loans_enforce_max_active_per_member_insert
                BEFORE INSERT ON Loans
                FOR EACH ROW
                WHEN NEW.ReturnedAtUtc IS NULL
                BEGIN
                    SELECT RAISE(ABORT, 'MAX_ACTIVE_LOANS_PER_MEMBER')
                    WHERE (
                        SELECT COUNT(*)
                        FROM Loans
                        WHERE MemberId = NEW.MemberId
                          AND ReturnedAtUtc IS NULL
                    ) >= 5;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_loans_enforce_max_active_per_member_insert;");
        }
    }
}
