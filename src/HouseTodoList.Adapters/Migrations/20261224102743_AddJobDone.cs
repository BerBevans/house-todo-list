using Microsoft.EntityFrameworkCore.Migrations;

namespace HouseTodoList.Adapters.Migrations;

/// <inheritdoc />
public partial class AddJobDone : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.AddColumn<bool>(
            name: "Done",
            table: "Jobs",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.DropColumn(
            name: "Done",
            table: "Jobs");
    }
}
