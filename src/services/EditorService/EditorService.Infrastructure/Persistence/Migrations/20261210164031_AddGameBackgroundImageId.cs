using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EditorService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210164031_AddGameBackgroundImageId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "BackgroundImageId",
            table: "Games",
            type: "uniqueidentifier",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BackgroundImageId",
            table: "Games");
    }
}
