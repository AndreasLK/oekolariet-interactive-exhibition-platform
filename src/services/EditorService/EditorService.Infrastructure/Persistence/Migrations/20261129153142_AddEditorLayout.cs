using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EditorService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129153142_AddEditorLayout : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DurationSeconds",
            table: "Games",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Position_X",
            table: "CategoryReceivers",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<double>(
            name: "Position_Y",
            table: "CategoryReceivers",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<int>(
            name: "Scale_Percent",
            table: "CategoryReceivers",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AlterColumn<Guid>(
            name: "ImageId",
            table: "CategoryItems",
            type: "uniqueidentifier",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier");

        migrationBuilder.AlterColumn<string>(
            name: "Explanation",
            table: "CategoryItems",
            type: "nvarchar(max)",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(max)");

        migrationBuilder.AddColumn<int>(
            name: "Scale_Percent",
            table: "CategoryItems",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<double>(
            name: "SpawnArea_Height",
            table: "CategoryItems",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<double>(
            name: "SpawnArea_Width",
            table: "CategoryItems",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<double>(
            name: "SpawnArea_X",
            table: "CategoryItems",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<double>(
            name: "SpawnArea_Y",
            table: "CategoryItems",
            type: "float",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<int>(
            name: "SpawnRate_Count",
            table: "CategoryItems",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "SpawnRate_IntervalSeconds",
            table: "CategoryItems",
            type: "int",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DurationSeconds",
            table: "Games");

        migrationBuilder.DropColumn(
            name: "Position_X",
            table: "CategoryReceivers");

        migrationBuilder.DropColumn(
            name: "Position_Y",
            table: "CategoryReceivers");

        migrationBuilder.DropColumn(
            name: "Scale_Percent",
            table: "CategoryReceivers");

        migrationBuilder.DropColumn(
            name: "Scale_Percent",
            table: "CategoryItems");

        migrationBuilder.DropColumn(
            name: "SpawnArea_Height",
            table: "CategoryItems");

        migrationBuilder.DropColumn(
            name: "SpawnArea_Width",
            table: "CategoryItems");

        migrationBuilder.DropColumn(
            name: "SpawnArea_X",
            table: "CategoryItems");

        migrationBuilder.DropColumn(
            name: "SpawnArea_Y",
            table: "CategoryItems");

        migrationBuilder.DropColumn(
            name: "SpawnRate_Count",
            table: "CategoryItems");

        migrationBuilder.DropColumn(
            name: "SpawnRate_IntervalSeconds",
            table: "CategoryItems");

        migrationBuilder.AlterColumn<Guid>(
            name: "ImageId",
            table: "CategoryItems",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uniqueidentifier",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Explanation",
            table: "CategoryItems",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldNullable: true);
    }
}
