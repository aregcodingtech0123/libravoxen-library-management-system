using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libravoxen.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameLanguageIso6391ToIsoCodeSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Iso6391",
                table: "Languages",
                newName: "IsoCode");

            migrationBuilder.RenameIndex(
                name: "IX_Languages_Iso6391",
                table: "Languages",
                newName: "IX_Languages_IsoCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "IsoCode",
                table: "Languages",
                newName: "Iso6391");

            migrationBuilder.RenameIndex(
                name: "IX_Languages_IsoCode",
                table: "Languages",
                newName: "IX_Languages_Iso6391");
        }
    }
}
