using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlugGo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerAndApprovalToChargingStations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Action",
                table: "StationRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ChargingStationId",
                table: "StationRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedById",
                table: "StationRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "ChargingStations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedBy",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsApproved",
                table: "ChargingStations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "ChargingStations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Action",
                table: "StationRequests");

            migrationBuilder.DropColumn(
                name: "ChargingStationId",
                table: "StationRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedById",
                table: "StationRequests");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "ChargingStations");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                table: "ChargingStations");

            migrationBuilder.DropColumn(
                name: "IsApproved",
                table: "ChargingStations");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "ChargingStations");
        }
    }
}
