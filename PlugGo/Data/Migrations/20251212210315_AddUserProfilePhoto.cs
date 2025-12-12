using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlugGo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserProfilePhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProfilePhotoContentType",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "ProfilePhotoData",
                table: "UserProfiles",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProfilePhotoFileName",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ProfilePhotoUploadedUtc",
                table: "UserProfiles",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProfilePhotoContentType",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "ProfilePhotoData",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "ProfilePhotoFileName",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "ProfilePhotoUploadedUtc",
                table: "UserProfiles");
        }
    }
}
