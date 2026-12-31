using Microsoft.EntityFrameworkCore.Migrations;

namespace HouseTodoList.Adapters.Migrations;

/// <inheritdoc />
public partial class AddJobArea : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // Not AddForeignKey: for SQLite, EF rebuilds the table to add one, which loses the default on Done.
        migrationBuilder.Sql("""ALTER TABLE "Jobs" ADD COLUMN "AreaId" TEXT NULL REFERENCES "Areas" ("Id") ON DELETE SET NULL;""");
        migrationBuilder.Sql("""CREATE INDEX "IX_Jobs_AreaId" ON "Jobs" ("AreaId");""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // Not DropColumn, for the same reason. SQLite can drop the column because its foreign key is written on it.
        migrationBuilder.Sql("""DROP INDEX "IX_Jobs_AreaId";""");
        migrationBuilder.Sql("""ALTER TABLE "Jobs" DROP COLUMN "AreaId";""");
    }
}
