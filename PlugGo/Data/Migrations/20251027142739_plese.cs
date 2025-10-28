using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlugGo.Data.Migrations
{
    /// <inheritdoc />
    public partial class plese : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "ChargingStations");

            migrationBuilder.RenameColumn(
                name: "RequestedByUserId",
                table: "StationRequests",
                newName: "UserId");

            migrationBuilder.RenameColumn(
                name: "Notes",
                table: "StationRequests",
                newName: "OpeningHours");

            migrationBuilder.RenameColumn(
                name: "OperatorName",
                table: "ChargingStations",
                newName: "OpeningHours");

            migrationBuilder.RenameColumn(
                name: "Longitude",
                table: "ChargingStations",
                newName: "Lng");

            migrationBuilder.RenameColumn(
                name: "Latitude",
                table: "ChargingStations",
                newName: "Lat");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "StationRequests",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdminNote",
                table: "StationRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConnectorTypesCsv",
                table: "StationRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "StationRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConnectorTypesCsv",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "ChargingStations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "StationRequestPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StationRequestId = table.Column<int>(type: "int", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StationRequestPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StationRequestPhotos_StationRequests_StationRequestId",
                        column: x => x.StationRequestId,
                        principalTable: "StationRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StationRequestPhotos_StationRequestId",
                table: "StationRequestPhotos",
                column: "StationRequestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StationRequestPhotos");

            migrationBuilder.DropColumn(
                name: "AdminNote",
                table: "StationRequests");

            migrationBuilder.DropColumn(
                name: "ConnectorTypesCsv",
                table: "StationRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "StationRequests");

            migrationBuilder.DropColumn(
                name: "ConnectorTypesCsv",
                table: "ChargingStations");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "ChargingStations");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "StationRequests",
                newName: "RequestedByUserId");

            migrationBuilder.RenameColumn(
                name: "OpeningHours",
                table: "StationRequests",
                newName: "Notes");

            migrationBuilder.RenameColumn(
                name: "OpeningHours",
                table: "ChargingStations",
                newName: "OperatorName");

            migrationBuilder.RenameColumn(
                name: "Lng",
                table: "ChargingStations",
                newName: "Longitude");

            migrationBuilder.RenameColumn(
                name: "Lat",
                table: "ChargingStations",
                newName: "Latitude");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "StationRequests",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ChargingStations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "ChargingStations",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
