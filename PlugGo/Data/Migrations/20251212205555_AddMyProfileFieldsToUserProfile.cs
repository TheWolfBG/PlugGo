using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlugGo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMyProfileFieldsToUserProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Bio",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredConnectorsCsv",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleBrand",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleModel",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleTrim",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleType",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VehicleYear",
                table: "UserProfiles",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Bio",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "City",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "PreferredConnectorsCsv",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "VehicleBrand",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "VehicleModel",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "VehicleTrim",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "VehicleType",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "VehicleYear",
                table: "UserProfiles");
        }
    }
}
