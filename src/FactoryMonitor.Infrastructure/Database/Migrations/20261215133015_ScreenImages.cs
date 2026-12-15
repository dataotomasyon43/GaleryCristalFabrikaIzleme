using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMonitor.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ScreenImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "screen_images",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    hash = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    data = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screen_images", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_screen_images_hash",
                table: "screen_images",
                column: "hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "screen_images");
        }
    }
}
