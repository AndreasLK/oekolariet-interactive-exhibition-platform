using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScreenManagerService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScreenReadinessAndForcedCommands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanAcceptChanges",
                table: "Screens",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReadinessUpdatedAtUtc",
                table: "Screens",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsForced",
                table: "ScreenCommands",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanAcceptChanges",
                table: "Screens");

            migrationBuilder.DropColumn(
                name: "ReadinessUpdatedAtUtc",
                table: "Screens");

            migrationBuilder.DropColumn(
                name: "IsForced",
                table: "ScreenCommands");
        }
    }
}
