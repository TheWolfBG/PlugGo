using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlugGo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AppStationsPhotoAndDesc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhotoContentType",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "PhotoImageData",
                table: "ChargingStations",
                type: "varbinary(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "ChargingStations");

            migrationBuilder.DropColumn(
                name: "PhotoContentType",
                table: "ChargingStations");

            migrationBuilder.DropColumn(
                name: "PhotoImageData",
                table: "ChargingStations");
        }
    }
}
