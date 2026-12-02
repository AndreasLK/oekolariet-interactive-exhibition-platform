using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScreenManagerService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScreenAllowedAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScreenAllowedAssets",
                columns: table => new
                {
                    ScreenId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ImageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScreenAllowedAssets", x => new { x.ScreenId, x.ImageId });
                    table.ForeignKey(
                        name: "FK_ScreenAllowedAssets_Screens_ScreenId",
                        column: x => x.ScreenId,
                        principalTable: "Screens",
                        principalColumn: "ScreenId",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScreenAllowedAssets");
        }
    }
}
