using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EditorService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128194401_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Games",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                EditLock_LockToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EditLock_HolderName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                EditLock_DeviceName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                EditLock_LockedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                EditLock_ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Discriminator = table.Column<string>(type: "nvarchar(21)", maxLength: 21, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Games", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CategoryItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Explanation = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ImageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CategoryReceiverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SortingGameEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CategoryItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_CategoryItems_Games_SortingGameEntityId",
                    column: x => x.SortingGameEntityId,
                    principalTable: "Games",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CategoryReceivers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Color = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ImageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SortingGameEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CategoryReceivers", x => x.Id);
                table.ForeignKey(
                    name: "FK_CategoryReceivers_Games_SortingGameEntityId",
                    column: x => x.SortingGameEntityId,
                    principalTable: "Games",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CategoryItems_SortingGameEntityId",
            table: "CategoryItems",
            column: "SortingGameEntityId");

        migrationBuilder.CreateIndex(
            name: "IX_CategoryReceivers_SortingGameEntityId",
            table: "CategoryReceivers",
            column: "SortingGameEntityId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CategoryItems");

        migrationBuilder.DropTable(
            name: "CategoryReceivers");

        migrationBuilder.DropTable(
            name: "Games");
    }
}
