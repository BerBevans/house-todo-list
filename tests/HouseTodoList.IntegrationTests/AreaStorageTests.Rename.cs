using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.IntegrationTests;

public sealed partial class AreaStorageTests
{
    [Fact]
    public async Task ARenamedAreaKeepsItsJobsAndIsListedByItsNewName()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var job = new Job(JobId.New(), houseId, "Fix the tap", DateTimeOffset.UnixEpoch, AreaId: kitchen.Id);
        using var scope = provider.CreateScope();
        var areas = scope.ServiceProvider.GetRequiredService<IAreaRepository>();
        var jobs = scope.ServiceProvider.GetRequiredService<IJobRepository>();
        await areas.AddAsync(kitchen).ConfigureAwait(true);
        await areas.AddAsync(garden).ConfigureAwait(true);
        await jobs.AddAsync(job).ConfigureAwait(true);

        var result = await new RenameArea(areas).RenameAsync(houseId, kitchen.Id, "  Pantry  ").ConfigureAwait(true);

        var renamed = kitchen with { Name = "Pantry" };
        Assert.Equal(new RenameAreaResult(true, Area: renamed), result);
        Assert.Equal([garden, renamed], await areas.ListAsync(houseId).ConfigureAwait(true));
        Assert.Equal([job], await jobs.ListAsync(houseId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData("Garden")]
    [InlineData("GARDEN")]
    public async Task ARenameToAnotherAreasNameIsReportedAsTakenAndBothKeepTheirNames(string name)
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        await RunAsync((_, areas) => areas.AddAsync(kitchen)).ConfigureAwait(true);
        await AddAsync(houseId, "Garden").ConfigureAwait(true);

        var outcome = await RunAsync((_, areas) => areas.RenameAsync(houseId, kitchen.Id, name)).ConfigureAwait(true);

        Assert.Equal(AreaRenameOutcome.NameTaken, outcome);
        Assert.Equal(["Garden", "Kitchen"], await NamesAsync(houseId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ARenameThatFailsForAnotherReasonThrows()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        await RunAsync((_, areas) => areas.AddAsync(kitchen)).ConfigureAwait(true);
        await RunAsync((db, _) => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER RefuseUpdates BEFORE UPDATE ON Areas BEGIN SELECT RAISE(ABORT, 'refused'); END")).ConfigureAwait(true);

        var thrown = await Assert.ThrowsAsync<SqliteException>(
            () => RunAsync((_, areas) => areas.RenameAsync(houseId, kitchen.Id, "Pantry"))).ConfigureAwait(true);

        // SQLite's SQLITE_CONSTRAINT_TRIGGER.
        Assert.Equal(1811, thrown.SqliteExtendedErrorCode);
    }

    [Theory]
    [InlineData("Garden")]
    [InlineData("garden")]
    [InlineData("GARDEN")]
    public async Task AnAreaMayKeepItsOwnStoredNameOrChangeItsCase(string name)
    {
        var garden = new Area(AreaId.New(), houseId, "Garden");
        await RunAsync((_, areas) => areas.AddAsync(garden)).ConfigureAwait(true);

        var outcome = await RunAsync((_, areas) => areas.RenameAsync(houseId, garden.Id, name)).ConfigureAwait(true);

        Assert.Equal(AreaRenameOutcome.Renamed, outcome);
        Assert.Equal([name], await NamesAsync(houseId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ARenameStaysInsideItsHouse()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        var shed = new Area(AreaId.New(), HouseId.New(), "Shed");
        var theirGarden = new Area(AreaId.New(), shed.HouseId, "Garden");
        await RunAsync(async (db, areas) =>
        {
            db.Houses.Add(new House(shed.HouseId, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await areas.AddAsync(kitchen).ConfigureAwait(false);
            await areas.AddAsync(shed).ConfigureAwait(false);
            return await areas.AddAsync(theirGarden).ConfigureAwait(false);
        }).ConfigureAwait(true);

        var notOurs = await RunAsync((_, areas) => areas.RenameAsync(houseId, shed.Id, "Workshop")).ConfigureAwait(true);
        var ours = await RunAsync((_, areas) => areas.RenameAsync(houseId, kitchen.Id, "Garden")).ConfigureAwait(true);

        Assert.Equal(AreaRenameOutcome.NotFound, notOurs);
        Assert.Equal(AreaRenameOutcome.Renamed, ours);
        Assert.Equal(["Garden"], await NamesAsync(houseId).ConfigureAwait(true));
        Assert.Equal([theirGarden, shed], await RunAsync((_, areas) => areas.ListAsync(shed.HouseId)).ConfigureAwait(true));
    }
}
