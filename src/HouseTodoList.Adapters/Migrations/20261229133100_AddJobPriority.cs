using Microsoft.EntityFrameworkCore.Migrations;

namespace HouseTodoList.Adapters.Migrations;

/// <inheritdoc />
public partial class AddJobPriority : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.AddColumn<int>(
            name: "Priority",
            table: "Jobs",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // Not DropColumn: for SQLite, EF rebuilds the table from the earlier model, which loses the default on Done.
        migrationBuilder.Sql("""ALTER TABLE "Jobs" DROP COLUMN "Priority";""");
    }
}
