using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HouseTodoList.IntegrationTests;

public sealed partial class JobStorageTests
{
    [Fact]
    public async Task JobsStoredBeforeTheAreaColumnAreKeptWholeWithNoAreaAndTheColumnDefaultsStay()
    {
        await ReplaceWithAnOldJobAtAsync("CreateAreas").ConfigureAwait(true);
        var created = new DateTimeOffset(2, TimeSpan.Zero);
        Job[] older =
        [
            new(JobId.New(), OldHouseId, "high open", created, "note high", Priority: JobPriority.High),
            new(JobId.New(), OldHouseId, "medium done", created.AddTicks(1), "note medium", Done: true),
            new(JobId.New(), OldHouseId, "low open", created.AddTicks(2), "note low", Priority: JobPriority.Low),
        ];
        using (var old = OpenDatabase())
        {
            foreach (var job in older)
            {
                await old.Database.ExecuteSqlAsync(
                    $"INSERT INTO Jobs (Id, HouseId, Title, Created, Description, Done, Priority) VALUES ({job.Id.Value}, {OldHouseGuidText}, {job.Title}, {job.Created.UtcTicks}, {job.Description}, {job.Done}, {(int)job.Priority})").ConfigureAwait(true);
            }
        }

        provider = Start();
        var listed = await RunAsync((_, jobs) => jobs.ListAsync(OldHouseId)).ConfigureAwait(true);
        var later = JobId.New();
        var insertedAfter = await RunAsync(async (db, jobs) =>
        {
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO Jobs (Id, HouseId, Title, Created) VALUES ({later.Value}, {OldHouseGuidText}, 'later', 9)").ConfigureAwait(false);
            return await jobs.FindAsync(OldHouseId, later).ConfigureAwait(false);
        }).ConfigureAwait(true);

        var defaulted = new Job(new JobId(Guid.Parse(OldJobGuidText)), OldHouseId, "Old job", new DateTimeOffset(1, TimeSpan.Zero));
        Assert.Equal([older[0], defaulted, older[1], older[2]], listed);
        Assert.NotNull(insertedAfter);
        Assert.False(insertedAfter.Done);
        Assert.Equal(JobPriority.Medium, insertedAfter.Priority);
    }

    [Fact]
    public async Task TheJobAreaMigrationOnlyAddsTheColumnKeyAndIndexAndRollsBackKeepingTheJobs()
    {
        await ReplaceWithAnOldJobAtAsync("CreateAreas").ConfigureAwait(true);
        using var db = OpenDatabase();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO Jobs (Id, HouseId, Title, Created, Description, Done, Priority) VALUES ({Guid.NewGuid()}, {OldHouseGuidText}, 'done', 2, 'note', 1, -1)").ConfigureAwait(true);
        var before = await SchemaRecord.ReadAsync(ConnectionString).ConfigureAwait(true);
        var rowsBefore = await JobRowsAsync(db).ConfigureAwait(true);
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync("AddJobArea").ConfigureAwait(true);
        var applied = await SchemaRecord.ReadAsync(ConnectionString).ConfigureAwait(true);
        var areaId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"INSERT INTO Areas (Id, HouseId, Name) VALUES ({areaId}, {OldHouseGuidText}, 'Garden')").ConfigureAwait(true);
        var given = await db.Database.ExecuteSqlAsync($"UPDATE Jobs SET AreaId = {areaId} WHERE Title = 'done'").ConfigureAwait(true);
        await migrator.MigrateAsync("CreateAreas").ConfigureAwait(true);
        var rolledBack = await SchemaRecord.ReadAsync(ConnectionString).ConfigureAwait(true);
        var rowsAfter = await JobRowsAsync(db).ConfigureAwait(true);

        string[] added =
        [
            "column Jobs.AreaId TEXT notnull=0 default=none pk=0",
            "foreign key Jobs.AreaId to Areas.Id seq=0 update=NO ACTION delete=SET NULL match=NONE",
            "index Jobs.IX_Jobs_AreaId unique=0 origin=c partial=0 column 0=AreaId",
        ];
        Assert.Equal(before.Concat(added).Order(StringComparer.Ordinal), applied);
        Assert.Equal(1, given);
        Assert.Equal(before, rolledBack);
        Assert.Equal(2, rowsAfter.Count);
        Assert.Equal(rowsBefore, rowsAfter);
    }

    [Fact]
    public void TheModelSetsAJobsAreaToNullWhenTheAreaIsDeletedAndIndexesIt()
    {
        using var db = OpenDatabase();

        var job = db.Model.FindEntityType(typeof(Job))!;

        var key = Assert.Single(job.GetForeignKeys(), k => k.PrincipalEntityType.ClrType == typeof(Area));
        Assert.Equal([nameof(Job.AreaId)], key.Properties.Select(p => p.Name));
        Assert.Equal(DeleteBehavior.SetNull, key.DeleteBehavior);
        var index = Assert.Single(job.GetIndexes(), i => i.GetDatabaseName() == "IX_Jobs_AreaId");
        Assert.Equal([nameof(Job.AreaId)], index.Properties.Select(p => p.Name));
    }

    [Fact]
    public async Task AJobsAreaIsReadBackByListAndFindWithinItsOwnHouse()
    {
        var houseB = HouseId.New();
        var areaA = new Area(AreaId.New(), houseId, "Garden");
        var areaB = new Area(AreaId.New(), houseB, "Garden");
        var with = new Job(JobId.New(), houseId, "with", DateTimeOffset.UnixEpoch, AreaId: areaA.Id);
        var without = new Job(JobId.New(), houseId, "without", DateTimeOffset.UnixEpoch.AddHours(1));
        var theirs = new Job(JobId.New(), houseB, "theirs", DateTimeOffset.UnixEpoch, AreaId: areaB.Id);
        await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await AddAreasAsync(db, areaA, areaB).ConfigureAwait(false);
            await jobs.AddAsync(with).ConfigureAwait(false);
            await jobs.AddAsync(without).ConfigureAwait(false);
            await jobs.AddAsync(theirs).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);

        var (listed, foundWith, foundWithout, theirList) = await RunAsync(async (_, jobs) => (
            await jobs.ListAsync(houseId).ConfigureAwait(false),
            await jobs.FindAsync(houseId, with.Id).ConfigureAwait(false),
            await jobs.FindAsync(houseId, without.Id).ConfigureAwait(false),
            await jobs.ListAsync(houseB).ConfigureAwait(false))).ConfigureAwait(true);

        Assert.Equal([with, without], listed);
        Assert.Equal(with, foundWith);
        Assert.Equal(without, foundWithout);
        Assert.Equal([theirs], theirList);
    }

    [Fact]
    public async Task DeletingAnAreaLeavesItsOpenAndDoneJobsWithNoAreaAndOtherJobsAlone()
    {
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var shed = new Area(AreaId.New(), houseId, "Shed");
        var open = new Job(JobId.New(), houseId, "open", DateTimeOffset.UnixEpoch, "note open", Priority: JobPriority.High, AreaId: garden.Id);
        var done = new Job(JobId.New(), houseId, "done", DateTimeOffset.UnixEpoch.AddHours(1), "note done", Done: true, Priority: JobPriority.High, AreaId: garden.Id);
        var inShed = new Job(JobId.New(), houseId, "in shed", DateTimeOffset.UnixEpoch.AddHours(2), Priority: JobPriority.Low, AreaId: shed.Id);
        var nowhere = new Job(JobId.New(), houseId, "nowhere", DateTimeOffset.UnixEpoch.AddHours(3), Priority: JobPriority.Low);
        await RunAsync(async (db, _) =>
        {
            await AddAreasAsync(db, garden, shed).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
        await AddAndListAsync(open, done, inShed, nowhere).ConfigureAwait(true);

        var deleted = await RunAsync((db, _) => db.Database.ExecuteSqlAsync($"DELETE FROM Areas WHERE Id = {garden.Id.Value}")).ConfigureAwait(true);
        var stored = await RunAsync((_, jobs) => jobs.ListAsync(houseId)).ConfigureAwait(true);

        Assert.Equal(1, deleted);
        Assert.Equal([open with { AreaId = null }, done with { AreaId = null }, inShed, nowhere], stored);
    }

    [Fact]
    public async Task AnAddIntoAnAreaThatHasGoneSaysSoStoresNothingAndLeavesTheContextUsable()
    {
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var lost = new Job(JobId.New(), houseId, "lost", DateTimeOffset.UnixEpoch, AreaId: AreaId.New());
        var nowhere = new Job(JobId.New(), houseId, "nowhere", DateTimeOffset.UnixEpoch.AddHours(1));
        var inGarden = new Job(JobId.New(), houseId, "in garden", DateTimeOffset.UnixEpoch.AddHours(2), AreaId: garden.Id);

        var (added, listed, areas, later, stored) = await RunAsync(async (db, jobs) =>
        {
            await AddAreasAsync(db, garden).ConfigureAwait(false);
            var first = await jobs.AddAsync(lost).ConfigureAwait(false);
            var jobsThen = await jobs.ListAsync(houseId).ConfigureAwait(false);
            var areasThen = await new AreaRepository(db).ListAsync(houseId).ConfigureAwait(false);
            bool[] results = [await jobs.AddAsync(nowhere).ConfigureAwait(false), await jobs.AddAsync(inGarden).ConfigureAwait(false)];
            return (first, jobsThen, areasThen, results, await jobs.ListAsync(houseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.False(added);
        Assert.Empty(listed);
        Assert.Equal([garden], areas);
        Assert.Equal([true, true], later);
        Assert.Equal([nowhere, inGarden], stored);
    }

    [Fact]
    public async Task AnUpdateIntoAnAreaThatHasGoneIsToldApartFromAJobThatIsNotFound()
    {
        var houseB = HouseId.New();
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var open = new Job(JobId.New(), houseId, "open in A", DateTimeOffset.UnixEpoch, "note", Priority: JobPriority.High, AreaId: garden.Id);
        var done = new Job(JobId.New(), houseId, "done in A", DateTimeOffset.UnixEpoch.AddHours(1), Done: true);
        var theirs = new Job(JobId.New(), houseB, "open in B", DateTimeOffset.UnixEpoch);

        var (outcomes, stored) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await AddAreasAsync(db, garden).ConfigureAwait(false);
            await jobs.AddAsync(open).ConfigureAwait(false);
            await jobs.AddAsync(done).ConfigureAwait(false);
            await jobs.AddAsync(theirs).ConfigureAwait(false);
            var gone = AreaChange.To(AreaId.New());
            List<JobUpdateOutcome> results = [];
            foreach (var jobId in new[] { open.Id, done.Id, theirs.Id, JobId.New() })
            {
                results.Add(await jobs.UpdateAsync(houseId, jobId, "new", "new note", JobPriority.Low, gone).ConfigureAwait(false));
            }

            Job[] after = [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)];
            return (results, after);
        }).ConfigureAwait(true);

        Assert.Equal([JobUpdateOutcome.AreaGone, JobUpdateOutcome.NotFound, JobUpdateOutcome.NotFound, JobUpdateOutcome.NotFound], outcomes);
        Assert.Equal([open, done, theirs], stored);
    }

    [Fact]
    public async Task AnAddOrUpdateThatFailsForAnotherReasonThrowsRatherThanReportingTheAreaGone()
    {
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var job = new Job(JobId.New(), houseId, "Fix the gutter", DateTimeOffset.UnixEpoch, AreaId: garden.Id);
        await RunAsync(async (db, jobs) =>
        {
            await AddAreasAsync(db, garden).ConfigureAwait(false);
            return await jobs.AddAsync(job).ConfigureAwait(false);
        }).ConfigureAwait(true);
        await RunAsync((db, _) => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER RefuseUpdates BEFORE UPDATE ON Jobs BEGIN SELECT RAISE(ABORT, 'refused'); END")).ConfigureAwait(true);

        // The add reuses the job's ID.
        await Assert.ThrowsAsync<DbUpdateException>(() => RunAsync((_, jobs) => jobs.AddAsync(job with { Title = "again" }))).ConfigureAwait(true);
        await Assert.ThrowsAsync<SqliteException>(
            () => RunAsync((_, jobs) => jobs.UpdateAsync(houseId, job.Id, "new", null, area: AreaChange.To(garden.Id)))).ConfigureAwait(true);

        Assert.Equal([job], await RunAsync((_, jobs) => jobs.ListAsync(houseId)).ConfigureAwait(true));
    }

    [Fact]
    public async Task EditingMarkingDoneAndReopeningKeepTheArea()
    {
        var area = new Area(AreaId.New(), houseId, "Garden");
        var job = new Job(JobId.New(), houseId, "open", DateTimeOffset.UnixEpoch, AreaId: area.Id);
        await RunAsync(async (db, jobs) =>
        {
            await AddAreasAsync(db, area).ConfigureAwait(false);
            await jobs.AddAsync(job).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
        Task<Job?> FindAsync() => RunAsync((_, jobs) => jobs.FindAsync(houseId, job.Id));

        await RunAsync((_, jobs) => jobs.UpdateAsync(houseId, job.Id, "new", "note", JobPriority.High)).ConfigureAwait(true);
        var editedWithPriority = await FindAsync().ConfigureAwait(true);
        await RunAsync((_, jobs) => jobs.UpdateAsync(houseId, job.Id, "newer", "newer note")).ConfigureAwait(true);
        var edited = await FindAsync().ConfigureAwait(true);
        await RunAsync((_, jobs) => jobs.MarkDoneAsync(houseId, job.Id)).ConfigureAwait(true);
        var done = await FindAsync().ConfigureAwait(true);
        await RunAsync((_, jobs) => jobs.ReopenAsync(houseId, job.Id)).ConfigureAwait(true);
        var reopened = await FindAsync().ConfigureAwait(true);

        var withPriority = job with { Title = "new", Description = "note", Priority = JobPriority.High };
        var renamed = withPriority with { Title = "newer", Description = "newer note" };
        Assert.Equal(withPriority, editedWithPriority);
        Assert.Equal(renamed, edited);
        Assert.Equal(renamed with { Done = true }, done);
        Assert.Equal(renamed, reopened);
    }

    [Fact]
    public async Task AnUpdateWritesTheAreaOnlyAsAskedAndOnlyForAnOpenJobOfTheHouse()
    {
        var houseB = HouseId.New();
        var first = new Area(AreaId.New(), houseId, "Garden");
        var second = new Area(AreaId.New(), houseId, "Shed");
        var areaB = new Area(AreaId.New(), houseB, "Garden");
        var open = new Job(JobId.New(), houseId, "open in A", DateTimeOffset.UnixEpoch, AreaId: first.Id);
        var done = new Job(JobId.New(), houseId, "done in A", DateTimeOffset.UnixEpoch.AddHours(1), Done: true, AreaId: first.Id);
        var theirs = new Job(JobId.New(), houseB, "open in B", DateTimeOffset.UnixEpoch, AreaId: areaB.Id);

        var (matched, afterSet, afterKeep, afterClear) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await AddAreasAsync(db, first, second, areaB).ConfigureAwait(false);
            await jobs.AddAsync(open).ConfigureAwait(false);
            await jobs.AddAsync(done).ConfigureAwait(false);
            await jobs.AddAsync(theirs).ConfigureAwait(false);
            var to = AreaChange.To(second.Id);
            List<JobUpdateOutcome> results = [await jobs.UpdateAsync(houseId, open.Id, "set", "note", area: to).ConfigureAwait(false)];
            var set = await jobs.FindAsync(houseId, open.Id).ConfigureAwait(false);
            results.Add(await jobs.UpdateAsync(houseId, open.Id, "kept", "kept note", JobPriority.Low).ConfigureAwait(false));
            var keep = await jobs.FindAsync(houseId, open.Id).ConfigureAwait(false);
            results.Add(await jobs.UpdateAsync(houseId, open.Id, "cleared", null, area: AreaChange.To(null)).ConfigureAwait(false));
            results.Add(await jobs.UpdateAsync(houseId, done.Id, "new", "note", JobPriority.High, to).ConfigureAwait(false));
            results.Add(await jobs.UpdateAsync(houseId, theirs.Id, "new", "note", JobPriority.High, to).ConfigureAwait(false));
            Job[] stored = [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)];
            return (results, set, keep, stored);
        }).ConfigureAwait(true);

        var wasSet = open with { Title = "set", Description = "note", AreaId = second.Id };
        var wasKept = wasSet with { Title = "kept", Description = "kept note", Priority = JobPriority.Low };
        Assert.Equal([JobUpdateOutcome.Updated, JobUpdateOutcome.Updated, JobUpdateOutcome.Updated, JobUpdateOutcome.NotFound, JobUpdateOutcome.NotFound], matched);
        Assert.Equal(wasSet, afterSet);
        Assert.Equal(wasKept, afterKeep);
        Assert.Equal([done, wasKept with { Title = "cleared", Description = null, AreaId = null }, theirs], afterClear);
    }

    private static async Task AddAreasAsync(HouseTodoListDbContext db, params Area[] toAdd)
    {
        var areas = new AreaRepository(db);
        foreach (var area in toAdd)
        {
            await areas.AddAsync(area).ConfigureAwait(false);
        }
    }

    /// <summary>Every column that was there before areas, of every job, as SQL literals.</summary>
    private static Task<List<string>> JobRowsAsync(HouseTodoListDbContext db) =>
        db.Database.SqlQueryRaw<string>(
            "SELECT quote(Id) || quote(HouseId) || quote(Title) || quote(Created) || quote(Description) || quote(Done) || quote(Priority) AS Value FROM Jobs ORDER BY Created").ToListAsync();
}
