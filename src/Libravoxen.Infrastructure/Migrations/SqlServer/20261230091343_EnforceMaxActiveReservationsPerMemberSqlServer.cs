using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libravoxen.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class EnforceMaxActiveReservationsPerMemberSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TRIGGER [trg_Reservations_EnforceMaxActivePerMember]
                ON [Reservations]
                AFTER INSERT, UPDATE
                AS
                BEGIN
                    SET NOCOUNT ON;

                    IF EXISTS (
                        SELECT 1
                        FROM (
                            SELECT DISTINCT [MemberId] AS [MemberId] FROM inserted
                            UNION
                            SELECT DISTINCT [MemberId] FROM deleted
                        ) AS [TouchedMembers]
                        WHERE (
                            SELECT COUNT(*)
                            FROM [Reservations] AS [r]
                            WHERE [r].[MemberId] = [TouchedMembers].[MemberId]
                              AND [r].[Status] IN ('Pending', 'ReadyForPickup')
                        ) > 3
                    )
                    BEGIN
                        THROW 51000, 'MAX_ACTIVE_RESERVATIONS_PER_MEMBER', 1;
                    END
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [trg_Reservations_EnforceMaxActivePerMember];");
        }
    }
}
