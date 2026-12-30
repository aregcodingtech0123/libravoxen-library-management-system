using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libravoxen.Infrastructure.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class EnforceMaxActiveReservationsPerMemberTrigger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_reservations_enforce_max_active_insert
                BEFORE INSERT ON Reservations
                FOR EACH ROW
                WHEN NEW.Status IN ('Pending', 'ReadyForPickup')
                BEGIN
                    SELECT RAISE(ABORT, 'MAX_ACTIVE_RESERVATIONS_PER_MEMBER')
                    WHERE (
                        SELECT COUNT(*)
                        FROM Reservations
                        WHERE MemberId = NEW.MemberId
                          AND Status IN ('Pending', 'ReadyForPickup')
                    ) >= 3;
                END;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_reservations_enforce_max_active_update
                BEFORE UPDATE OF Status, MemberId ON Reservations
                FOR EACH ROW
                WHEN NEW.Status IN ('Pending', 'ReadyForPickup')
                BEGIN
                    SELECT RAISE(ABORT, 'MAX_ACTIVE_RESERVATIONS_PER_MEMBER')
                    WHERE (
                        SELECT COUNT(*)
                        FROM Reservations
                        WHERE MemberId = NEW.MemberId
                          AND Status IN ('Pending', 'ReadyForPickup')
                          AND Id <> NEW.Id
                    ) >= 3;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_reservations_enforce_max_active_insert;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_reservations_enforce_max_active_update;");
        }
    }
}
