using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libravoxen.Infrastructure.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class RemoveBookScalarAuthorSqlite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Author",
                table: "Books");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Author",
                table: "Books",
                type: "TEXT",
                maxLength: 300,
                nullable: false,
                defaultValue: "");
        }
    }
}
