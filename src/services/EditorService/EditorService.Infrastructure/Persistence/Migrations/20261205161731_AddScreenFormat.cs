using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EditorService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205161731_AddScreenFormat : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ScreenFormat",
            table: "Games",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Landscape16x9");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ScreenFormat",
            table: "Games");
    }
}
