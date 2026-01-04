using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlugGo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddForbiddenWords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ForbiddenWords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Word = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    MatchWholeWord = table.Column<bool>(type: "bit", nullable: false),
                    IgnoreCase = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForbiddenWords", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ForbiddenWords_IsActive_Word",
                table: "ForbiddenWords",
                columns: new[] { "IsActive", "Word" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ForbiddenWords");
        }
    }
}
