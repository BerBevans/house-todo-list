using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HouseTodoList.IntegrationTests;

public sealed partial class JobStorageTests
{
    [Fact]
    public async Task AJobAddedOrMadeWithNoPriorityIsStoredAsMedium()
    {
        var made = new Job(JobId.New(), houseId, "made", DateTimeOffset.UnixEpoch);
        await RunAsync(async (db, jobs) =>
        {
            await jobs.AddAsync(made).ConfigureAwait(false);
            return await new AddJob(jobs, new AreaRepository(db), TimeProvider.System).AddAsync(houseId, "added", null).ConfigureAwait(false);
        }).ConfigureAwait(true);

        var (listed, stored) = await RunAsync(async (db, jobs) =>
            (await jobs.ListAsync(houseId).ConfigureAwait(false), await StoredPrioritiesAsync(db).ConfigureAwait(false))).ConfigureAwait(true);

        Assert.Equal([JobPriority.Medium, JobPriority.Medium], listed.Select(j => j.Priority));
        Assert.Equal([0, 0], stored);
    }

    [Fact]
    public async Task AJobStoredBeforeThePriorityColumnIsMediumAndOtherwiseUnchanged()
    {
        await ReplaceWithAnOldJobAtAsync("AddJobDone").ConfigureAwait(true);

        provider = Start();
        var (listed, stored) = await RunAsync(async (db, jobs) =>
            (await jobs.ListAsync(OldHouseId).ConfigureAwait(false), await StoredPrioritiesAsync(db).ConfigureAwait(false))).ConfigureAwait(true);

        var expected = new Job(new JobId(Guid.Parse(OldJobGuidText)), OldHouseId, "Old job", new DateTimeOffset(1, TimeSpan.Zero), Priority: JobPriority.Medium);
        Assert.Equal([expected], listed);
        Assert.Equal([0], stored);
    }

    [Fact]
    public async Task HighAndLowPrioritiesAreStoredAsMinusOneAndOneAndReadBack()
    {
        var high = new Job(JobId.New(), houseId, "high", DateTimeOffset.UnixEpoch, Priority: JobPriority.High);
        var low = new Job(JobId.New(), houseId, "low", DateTimeOffset.UnixEpoch.AddHours(1), Priority: JobPriority.Low);
        await AddAndListAsync(high, low).ConfigureAwait(true);

        var (listed, stored) = await RunAsync(async (db, jobs) =>
            (await jobs.ListAsync(houseId).ConfigureAwait(false), await StoredPrioritiesAsync(db).ConfigureAwait(false))).ConfigureAwait(true);

        Assert.Equal([JobPriority.High, JobPriority.Low], listed.Select(j => j.Priority));
        Assert.Equal([-1, 1], stored);
    }

    [Fact]
    public async Task EditingTheTitleAndDescriptionKeepsThePriority()
    {
        var high = new Job(JobId.New(), houseId, "high", DateTimeOffset.UnixEpoch, Priority: JobPriority.High);
        var low = new Job(JobId.New(), houseId, "low", DateTimeOffset.UnixEpoch.AddHours(1), Priority: JobPriority.Low);
        await AddAndListAsync(high, low).ConfigureAwait(true);

        await RunAsync((_, jobs) => jobs.UpdateAsync(houseId, high.Id, "new high", "note high")).ConfigureAwait(true);
        await RunAsync((_, jobs) => jobs.UpdateAsync(houseId, low.Id, "new low", "note low")).ConfigureAwait(true);
        var stored = await RunAsync((_, jobs) => jobs.ListAsync(houseId)).ConfigureAwait(true);

        Assert.Equal([high with { Title = "new high", Description = "note high" }, low with { Title = "new low", Description = "note low" }], stored);
    }

    [Fact]
    public async Task AnUpdateWritesThePriorityOnlyWhenGivenAndOnlyForAnOpenJobOfTheHouse()
    {
        var houseB = HouseId.New();
        var open = new Job(JobId.New(), houseId, "open in A", DateTimeOffset.UnixEpoch, Priority: JobPriority.High);
        var done = new Job(JobId.New(), houseId, "done in A", DateTimeOffset.UnixEpoch.AddHours(1), Done: true, Priority: JobPriority.High);
        var theirs = new Job(JobId.New(), houseB, "open in B", DateTimeOffset.UnixEpoch, Priority: JobPriority.High);

        var (matched, changed, keptText) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(open).ConfigureAwait(false);
            await jobs.AddAsync(done).ConfigureAwait(false);
            await jobs.AddAsync(theirs).ConfigureAwait(false);
            JobUpdateOutcome[] results =
            [
                await jobs.UpdateAsync(houseId, open.Id, "new", "note", JobPriority.Low).ConfigureAwait(false),
                await jobs.UpdateAsync(houseId, done.Id, "new", "note", JobPriority.Low).ConfigureAwait(false),
                await jobs.UpdateAsync(houseId, theirs.Id, "new", "note", JobPriority.Low).ConfigureAwait(false),
            ];
            Job[] afterPriority = [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)];
            await jobs.UpdateAsync(houseId, open.Id, "newer", "newer note").ConfigureAwait(false);
            return (results, afterPriority, await jobs.FindAsync(houseId, open.Id).ConfigureAwait(false));
        }).ConfigureAwait(true);

        var updated = open with { Title = "new", Description = "note", Priority = JobPriority.Low };
        Assert.Equal([JobUpdateOutcome.Updated, JobUpdateOutcome.NotFound, JobUpdateOutcome.NotFound], matched);
        Assert.Equal([done, updated, theirs], changed);
        Assert.Equal(updated with { Title = "newer", Description = "newer note" }, keptText);
    }

    [Fact]
    public async Task MarkingDoneAndReopeningKeepThePriority()
    {
        var high = new Job(JobId.New(), houseId, "high", DateTimeOffset.UnixEpoch, Priority: JobPriority.High);
        var low = new Job(JobId.New(), houseId, "low", DateTimeOffset.UnixEpoch.AddHours(1), Priority: JobPriority.Low);
        await AddAndListAsync(high, low).ConfigureAwait(true);

        await RunAsync(async (_, jobs) =>
            await jobs.MarkDoneAsync(houseId, high.Id).ConfigureAwait(false)
            && await jobs.MarkDoneAsync(houseId, low.Id).ConfigureAwait(false)).ConfigureAwait(true);
        var done = await RunAsync((_, jobs) => jobs.ListAsync(houseId)).ConfigureAwait(true);
        await RunAsync(async (_, jobs) =>
            await jobs.ReopenAsync(houseId, high.Id).ConfigureAwait(false)
            && await jobs.ReopenAsync(houseId, low.Id).ConfigureAwait(false)).ConfigureAwait(true);
        var reopened = await RunAsync((_, jobs) => jobs.ListAsync(houseId)).ConfigureAwait(true);

        Assert.Equal([high with { Done = true }, low with { Done = true }], done);
        Assert.Equal([high, low], reopened);
    }

    [Fact]
    public async Task ThePriorityMigrationOnlyAddsTheColumnAndRollingItBackRemovesIt()
    {
        await ReplaceWithAnOldJobAtAsync("AddJobDone").ConfigureAwait(true);
        var before = await SchemaRecord.ReadAsync(ConnectionString).ConfigureAwait(true);
        using var db = OpenDatabase();
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync("AddJobPriority").ConfigureAwait(true);
        var applied = await SchemaRecord.ReadAsync(ConnectionString).ConfigureAwait(true);
        await migrator.MigrateAsync("AddJobDone").ConfigureAwait(true);
        var rolledBack = await SchemaRecord.ReadAsync(ConnectionString).ConfigureAwait(true);

        var added = "column Jobs.Priority INTEGER notnull=1 default=0 pk=0";
        Assert.Equal(before.Append(added).Order(StringComparer.Ordinal), applied);
        Assert.Equal(before, rolledBack);
    }
}
