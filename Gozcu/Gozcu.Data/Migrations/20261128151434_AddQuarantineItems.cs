using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gozcu.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddQuarantineItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuarantineItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OriginalPath = table.Column<string>(type: "TEXT", nullable: false),
                    QuarantinePath = table.Column<string>(type: "TEXT", nullable: false),
                    FileHash = table.Column<string>(type: "TEXT", nullable: false),
                    QuarantinedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ProcessName = table.Column<string>(type: "TEXT", nullable: true),
                    Reason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuarantineItems", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuarantineItems_FileHash",
                table: "QuarantineItems",
                column: "FileHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuarantineItems");
        }
    }
}
