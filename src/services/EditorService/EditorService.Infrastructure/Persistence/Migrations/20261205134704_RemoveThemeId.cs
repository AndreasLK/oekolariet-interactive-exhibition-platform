using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EditorService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205134704_RemoveThemeId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ThemeId",
            table: "Games");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ThemeId",
            table: "Games",
            type: "uniqueidentifier",
            nullable: true);
    }
}
