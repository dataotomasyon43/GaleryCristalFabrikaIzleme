using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMonitor.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class MachineTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "machine_tag_mappings",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    role = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machine_tag_mappings", x => x.id);
                    table.ForeignKey(
                        name: "fk_machine_tag_mappings_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_machine_tag_mappings_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_machine_tag_mappings_machine_id_role",
                table: "machine_tag_mappings",
                columns: new[] { "machine_id", "role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_machine_tag_mappings_tag_id",
                table: "machine_tag_mappings",
                column: "tag_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "machine_tag_mappings");
        }
    }
}
