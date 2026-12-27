using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.IntegrationTests;

public sealed class JobStorageTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private ServiceProvider provider;
    private readonly HouseId houseId;

    public JobStorageTests()
    {
        provider = Start();
        using var scope = provider.CreateScope();
        houseId = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>().Houses.Single().Id;
    }

    private string DatabasePath => Path.Combine(folder, "house-todo.db");

    public void Dispose()
    {
        provider.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task AJobIsReadBackAsItWasAddedToTheTick()
    {
        var added = new Job(JobId.New(), houseId, "Fix the gutter", new DateTimeOffset(2026, 12, 6, 15, 49, 9, TimeSpan.Zero).AddTicks(1234567));

        var listed = await RunAsync(async (_, jobs) =>
        {
            await jobs.AddAsync(added).ConfigureAwait(false);
            return await jobs.ListAsync(houseId).ConfigureAwait(false);
        }).ConfigureAwait(true);

        var job = Assert.Single(listed);
        Assert.Equal(added.Id, job.Id);
        Assert.Equal(houseId, job.HouseId);
        Assert.Equal("Fix the gutter", job.Title);
        Assert.Equal(added.Created.UtcTicks, job.Created.UtcTicks);
        Assert.Equal(TimeSpan.Zero, job.Created.Offset);
        Assert.Equal(1234567, job.Created.Ticks % 10_000_000);
    }

    [Fact]
    public async Task JobsAreListedOldestFirst()
    {
        var listed = await AddAndListAsync(
            At(new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero), "third"),
            At(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), "first"),
            At(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), "second")).ConfigureAwait(true);

        Assert.Equal(["first", "second", "third"], listed.Select(j => j.Title));
    }

    [Fact]
    public async Task CreatedTimesThatDifferByLessThanASecondKeepTheirOrder()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        var listed = await AddAndListAsync(At(start.AddTicks(2), "later"), At(start.AddTicks(1), "earlier")).ConfigureAwait(true);

        Assert.Equal(["earlier", "later"], listed.Select(j => j.Title));
    }

    [Fact]
    public async Task JobsCreatedAtTheSameTimeAreListedByIdOnEveryLoad()
    {
        var created = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var low = new Job(new JobId(Guid.Parse("11111111-1111-1111-1111-111111111111")), houseId, "low", created);
        var middle = new Job(new JobId(Guid.Parse("44444444-4444-4444-4444-444444444444")), houseId, "middle", created);
        var high = new Job(new JobId(Guid.Parse("77777777-7777-7777-7777-777777777777")), houseId, "high", created);

        var (first, second) = await RunAsync(async (_, jobs) =>
        {
            await jobs.AddAsync(middle).ConfigureAwait(false);
            await jobs.AddAsync(high).ConfigureAwait(false);
            await jobs.AddAsync(low).ConfigureAwait(false);
            return (await jobs.ListAsync(houseId).ConfigureAwait(false), await jobs.ListAsync(houseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal(["low", "middle", "high"], first.Select(j => j.Title));
        Assert.Equal(["low", "middle", "high"], second.Select(j => j.Title));
    }

    [Fact]
    public async Task CreatedTimesAreOrderedByTheInstantWhateverTheirOffset()
    {
        var listed = await AddAndListAsync(
            At(new DateTimeOffset(2026, 12, 1, 10, 30, 0, TimeSpan.Zero), "second"),
            At(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.FromHours(2)), "first")).ConfigureAwait(true);

        Assert.Equal(["first", "second"], listed.Select(j => j.Title));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), listed[0].Created);
    }

    [Fact]
    public async Task AHouseSeesOnlyItsOwnJobs()
    {
        var otherHouse = HouseId.New();
        var created = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        var (own, other) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(otherHouse, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(new Job(JobId.New(), houseId, "own one", created)).ConfigureAwait(false);
            await jobs.AddAsync(new Job(JobId.New(), houseId, "own two", created.AddHours(1))).ConfigureAwait(false);
            await jobs.AddAsync(new Job(JobId.New(), otherHouse, "theirs", created)).ConfigureAwait(false);
            return (await jobs.ListAsync(houseId).ConfigureAwait(false), await jobs.ListAsync(otherHouse).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal(["own one", "own two"], own.Select(j => j.Title));
        Assert.Equal(["theirs"], other.Select(j => j.Title));
    }

    [Fact]
    public async Task AHouseWithNoJobsHasAnEmptyListWhileAnotherHouseHasJobs()
    {
        var emptyHouse = HouseId.New();

        var listed = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(emptyHouse, "Empty"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(new Job(JobId.New(), houseId, "busy", DateTimeOffset.UnixEpoch)).ConfigureAwait(false);
            return await jobs.ListAsync(emptyHouse).ConfigureAwait(false);
        }).ConfigureAwait(true);

        Assert.Empty(listed);
    }

    [Fact]
    public async Task AJobSurvivesARestartWithoutReapplyingMigrations()
    {
        var added = new Job(JobId.New(), houseId, "Fix the gutter", new DateTimeOffset(2026, 12, 6, 15, 49, 9, TimeSpan.Zero).AddTicks(1234567));
        await RunAsync(async (_, jobs) =>
        {
            await jobs.AddAsync(added).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
        await provider.DisposeAsync().ConfigureAwait(true);

        provider = Start();
        var (listed, migrations) = await RunAsync(async (db, jobs) =>
            (await jobs.ListAsync(houseId).ConfigureAwait(false), (await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).Count())).ConfigureAwait(true);

        Assert.Equal([added], listed);
        Assert.Equal(5, migrations);
    }

    [Fact]
    public async Task AJobStoredBeforeTheDoneColumnIsOpen()
    {
        await provider.DisposeAsync().ConfigureAwait(true);
        File.Delete(DatabasePath);
        const string OldJobGuidText = "9B2D8C1A-7E64-4D0B-8F35-1A6C4E9D2B70";
        const string HouseGuidText = "3F6C1B52-0A7D-4E8B-9C21-5D4E7A8B9C10";
        var options = new DbContextOptionsBuilder<HouseTodoListDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString()).Options;
        using (var db = new HouseTodoListDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261220173338_AddJobDescription").ConfigureAwait(true);
            await db.Database.ExecuteSqlRawAsync($"INSERT INTO Houses (Id, Name) VALUES ('{HouseGuidText}', 'Number 12')").ConfigureAwait(true);
            await db.Database.ExecuteSqlRawAsync(
                $"INSERT INTO Jobs (Id, HouseId, Title, Created) VALUES ('{OldJobGuidText}', '{HouseGuidText}', 'Old job', 1)").ConfigureAwait(true);
        }

        provider = Start();
        var listed = await RunAsync((_, jobs) => jobs.ListAsync(new HouseId(Guid.Parse(HouseGuidText)))).ConfigureAwait(true);

        Assert.False(Assert.Single(listed).Done);
    }

    [Fact]
    public async Task AJobIsMarkedDoneOnlyThroughItsOwnHouseAndNoOtherJobChanges()
    {
        var houseB = HouseId.New();
        var inA = new Job(JobId.New(), houseId, "in A", DateTimeOffset.UnixEpoch, "note A");
        var first = new Job(JobId.New(), houseB, "B1", DateTimeOffset.UnixEpoch, "note B1");
        var second = new Job(JobId.New(), houseB, "B2", DateTimeOffset.UnixEpoch.AddHours(1), "note B2");
        await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(inA).ConfigureAwait(false);
            await jobs.AddAsync(first).ConfigureAwait(false);
            await jobs.AddAsync(second).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
        Task<Job[]> StoredAsync() => RunAsync<Job[]>(async (_, jobs) =>
            [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)]);

        var refused = await RunAsync((_, jobs) => jobs.MarkDoneAsync(houseId, first.Id)).ConfigureAwait(true);
        var afterRefusal = await StoredAsync().ConfigureAwait(true);
        var marked = await RunAsync((_, jobs) => jobs.MarkDoneAsync(houseB, first.Id)).ConfigureAwait(true);
        var markedAgain = await RunAsync((_, jobs) => jobs.MarkDoneAsync(houseB, first.Id)).ConfigureAwait(true);
        var afterMarking = await StoredAsync().ConfigureAwait(true);

        Assert.False(refused);
        Assert.Equal([inA, first, second], afterRefusal);
        Assert.True(marked);
        Assert.True(markedAgain);
        Assert.Equal([inA, first with { Done = true }, second], afterMarking);
    }

    [Fact]
    public async Task ADescriptionWithLineBreaksIsStoredWholeAndAJobWithoutOneStoresNull()
    {
        var description = "Line one\nLine two\n" + new string('é', Job.DescriptionMaxLength - 18);
        var created = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

        var (listed, stored) = await RunAsync(async (db, jobs) =>
        {
            await jobs.AddAsync(new Job(JobId.New(), houseId, "with", created, description)).ConfigureAwait(false);
            await jobs.AddAsync(new Job(JobId.New(), houseId, "without", created.AddHours(1))).ConfigureAwait(false);
            return (
                await jobs.ListAsync(houseId).ConfigureAwait(false),
                await db.Database.SqlQueryRaw<string>("SELECT typeof(Description) AS Value FROM Jobs ORDER BY Created").ToListAsync().ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal(Job.DescriptionMaxLength, description.Length);
        Assert.Equal([description, null], listed.Select(j => j.Description));
        Assert.Equal(["text", "null"], stored);
    }

    [Fact]
    public async Task AJobAddedBeforeTheDescriptionColumnIsListedWithNoDescription()
    {
        await provider.DisposeAsync().ConfigureAwait(true);
        File.Delete(DatabasePath);
        const string OldJobGuidText = "9B2D8C1A-7E64-4D0B-8F35-1A6C4E9D2B70";
        const string HouseGuidText = "3F6C1B52-0A7D-4E8B-9C21-5D4E7A8B9C10";
        var options = new DbContextOptionsBuilder<HouseTodoListDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString()).Options;
        using (var db = new HouseTodoListDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261220071431_CreateJobs").ConfigureAwait(true);
            await db.Database.ExecuteSqlRawAsync($"INSERT INTO Houses (Id, Name) VALUES ('{HouseGuidText}', 'Number 12')").ConfigureAwait(true);
            await db.Database.ExecuteSqlRawAsync(
                $"INSERT INTO Jobs (Id, HouseId, Title, Created) VALUES ('{OldJobGuidText}', '{HouseGuidText}', 'Old job', 1)").ConfigureAwait(true);
        }

        provider = Start();
        var (listed, stored) = await RunAsync(async (db, jobs) =>
            (await jobs.ListAsync(new HouseId(Guid.Parse(HouseGuidText))).ConfigureAwait(false),
                await db.Database.SqlQueryRaw<string>("SELECT typeof(Description) AS Value FROM Jobs").ToListAsync().ConfigureAwait(false))).ConfigureAwait(true);

        var job = Assert.Single(listed);
        Assert.Equal("Old job", job.Title);
        Assert.Null(job.Description);
        Assert.Equal(["null"], stored);
    }

    [Fact]
    public async Task ATitleOfTheLongestLengthIsStoredWhole()
    {
        var title = string.Concat(Enumerable.Repeat("aé日b", Job.TitleMaxLength / 4));

        var listed = await AddAndListAsync(At(DateTimeOffset.UnixEpoch, title)).ConfigureAwait(true);

        Assert.Equal(Job.TitleMaxLength, title.Length);
        Assert.Equal(title, Assert.Single(listed).Title);
    }

    [Fact]
    public async Task AJobForAHouseThatDoesNotExistCannotBeStored()
    {
        var missing = HouseId.New();

        var (listed, count) = await RunAsync(async (db, jobs) =>
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => jobs.AddAsync(new Job(JobId.New(), missing, "Fix the gutter", DateTimeOffset.UnixEpoch))).ConfigureAwait(false);
            return (await jobs.ListAsync(missing).ConfigureAwait(false), await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Jobs").SingleAsync().ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Empty(listed);
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task JobIdsAreStoredAsUpperCaseGuidTextAndCreatedTimesAsOrderedIntegers()
    {
        const string JobGuidText = "9B2D8C1A-7E64-4D0B-8F35-1A6C4E9D2B70";
        var earlier = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var later = new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.FromHours(2));

        var (ids, houses, types, created) = await RunAsync(async (db, jobs) =>
        {
            await jobs.AddAsync(new Job(new JobId(Guid.Parse(JobGuidText)), houseId, "Fix the gutter", later)).ConfigureAwait(false);
            await jobs.AddAsync(new Job(JobId.New(), houseId, "Mow the lawn", earlier)).ConfigureAwait(false);
            return (
                await db.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM Jobs WHERE Title = 'Fix the gutter'").ToListAsync().ConfigureAwait(false),
                await db.Database.SqlQueryRaw<string>("SELECT HouseId AS Value FROM Jobs WHERE Title = 'Fix the gutter'").ToListAsync().ConfigureAwait(false),
                await db.Database.SqlQueryRaw<string>("SELECT typeof(Created) AS Value FROM Jobs ORDER BY Title").ToListAsync().ConfigureAwait(false),
                await db.Database.SqlQueryRaw<long>("SELECT Created AS Value FROM Jobs ORDER BY Created").ToListAsync().ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal([JobGuidText], ids);
        Assert.Equal([houseId.Value.ToString("D").ToUpperInvariant()], houses);
        Assert.Equal(["integer", "integer"], types);
        Assert.Equal([earlier.UtcTicks, later.UtcTicks], created);
    }

    [Fact]
    public async Task AHouseCanNeitherFindNorUpdateAnotherHousesJob()
    {
        var otherHouse = HouseId.New();
        var theirs = new Job(JobId.New(), otherHouse, "theirs", DateTimeOffset.UnixEpoch, "their note");
        var ours = new Job(JobId.New(), houseId, "ours", DateTimeOffset.UnixEpoch, "our note");

        var (found, updated, stored, kept) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(otherHouse, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(theirs).ConfigureAwait(false);
            await jobs.AddAsync(ours).ConfigureAwait(false);
            return (
                await jobs.FindAsync(houseId, theirs.Id).ConfigureAwait(false),
                await jobs.UpdateAsync(houseId, theirs.Id, "mine now", null).ConfigureAwait(false),
                await jobs.ListAsync(otherHouse).ConfigureAwait(false),
                await jobs.ListAsync(houseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Null(found);
        Assert.False(updated);
        Assert.Equal([theirs], stored);
        Assert.Equal([ours], kept);
    }

    [Theory]
    [InlineData("Front of the house")]
    [InlineData(null)]
    public async Task AHouseFindsAndUpdatesOnlyTheJobAskedForKeepingItsIdHouseAndCreatedTime(string? description)
    {
        var added = new Job(JobId.New(), houseId, "Fix the gutter", new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero).AddTicks(7), "Back of the house");
        var another = At(added.Created.AddHours(1), "Mow the lawn");

        var (found, updated, stored) = await RunAsync(async (_, jobs) =>
        {
            await jobs.AddAsync(added).ConfigureAwait(false);
            await jobs.AddAsync(another).ConfigureAwait(false);
            return (
                await jobs.FindAsync(houseId, added.Id).ConfigureAwait(false),
                await jobs.UpdateAsync(houseId, added.Id, "Mend the gutter", description).ConfigureAwait(false),
                await jobs.ListAsync(houseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal(added, found);
        Assert.True(updated);
        Assert.Equal([added with { Title = "Mend the gutter", Description = description }, another], stored);
    }

    [Fact]
    public async Task AJobIsDeletedOnlyThroughItsOwnHouseAndNoOtherJobGoesWithIt()
    {
        var houseB = HouseId.New();
        var inA = new Job(JobId.New(), houseId, "in A", DateTimeOffset.UnixEpoch);
        var first = new Job(JobId.New(), houseB, "B1", DateTimeOffset.UnixEpoch);
        var second = new Job(JobId.New(), houseB, "B2", DateTimeOffset.UnixEpoch.AddHours(1));

        var (refused, afterRefusal, deleted, afterDelete) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(inA).ConfigureAwait(false);
            await jobs.AddAsync(first).ConfigureAwait(false);
            await jobs.AddAsync(second).ConfigureAwait(false);
            async Task<Job[]> StoredAsync() =>
                [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)];
            return (
                await jobs.DeleteAsync(houseId, first.Id).ConfigureAwait(false),
                await StoredAsync().ConfigureAwait(false),
                await jobs.DeleteAsync(houseB, first.Id).ConfigureAwait(false),
                await StoredAsync().ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.False(refused);
        Assert.Equal([inA, first, second], afterRefusal);
        Assert.True(deleted);
        Assert.Equal([inA, second], afterDelete);
    }

    [Fact]
    public async Task AJobIsReopenedOnlyThroughItsOwnHouseAndOnlyItsStateChanges()
    {
        var houseB = HouseId.New();
        var inA = new Job(JobId.New(), houseId, "in A", DateTimeOffset.UnixEpoch.AddHours(1), "note A", Done: true);
        var first = new Job(JobId.New(), houseB, "B1", DateTimeOffset.UnixEpoch.AddHours(2), "note B1", Done: true);
        var second = new Job(JobId.New(), houseB, "B2", DateTimeOffset.UnixEpoch.AddHours(3), "note B2", Done: true);
        await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(inA).ConfigureAwait(false);
            await jobs.AddAsync(first).ConfigureAwait(false);
            await jobs.AddAsync(second).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
        Task<Job[]> StoredAsync() => RunAsync<Job[]>(async (_, jobs) =>
            [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)]);

        var refused = await RunAsync((_, jobs) => jobs.ReopenAsync(houseId, first.Id)).ConfigureAwait(true);
        var afterRefusal = await StoredAsync().ConfigureAwait(true);
        var reopened = await RunAsync((_, jobs) => jobs.ReopenAsync(houseB, first.Id)).ConfigureAwait(true);
        var reopenedAgain = await RunAsync((_, jobs) => jobs.ReopenAsync(houseB, first.Id)).ConfigureAwait(true);
        var afterReopening = await StoredAsync().ConfigureAwait(true);

        Assert.False(refused);
        Assert.Equal([inA, first, second], afterRefusal);
        Assert.True(reopened);
        Assert.True(reopenedAgain);
        Assert.Equal([inA, first with { Done = false }, second], afterReopening);
    }

    [Fact]
    public async Task ADoneJobCanBeDeletedAndTheOtherJobsAreUnchanged()
    {
        var done = new Job(JobId.New(), houseId, "done", DateTimeOffset.UnixEpoch, "done note", Done: true);
        var otherDone = new Job(JobId.New(), houseId, "other done", DateTimeOffset.UnixEpoch.AddHours(1), "other note", Done: true);
        var open = new Job(JobId.New(), houseId, "open", DateTimeOffset.UnixEpoch.AddHours(2), "open note");
        await AddAndListAsync(done, otherDone, open).ConfigureAwait(true);

        var deleted = await RunAsync((_, jobs) => jobs.DeleteAsync(houseId, done.Id)).ConfigureAwait(true);
        var stored = await RunAsync((_, jobs) => jobs.ListAsync(houseId)).ConfigureAwait(true);

        Assert.True(deleted);
        Assert.Equal([otherDone, open], stored);
    }

    [Fact]
    public async Task AnUpdateChangesOnlyAnOpenJobOfTheGivenHouse()
    {
        var houseB = HouseId.New();
        var open = new Job(JobId.New(), houseId, "open in A", DateTimeOffset.UnixEpoch.AddHours(1), "note open");
        var done = new Job(JobId.New(), houseId, "done in A", DateTimeOffset.UnixEpoch.AddHours(2), "note done", Done: true);
        var theirs = new Job(JobId.New(), houseB, "open in B", DateTimeOffset.UnixEpoch.AddHours(3), "note B");

        var (openMatched, doneMatched, theirsMatched, stored) = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await jobs.AddAsync(open).ConfigureAwait(false);
            await jobs.AddAsync(done).ConfigureAwait(false);
            await jobs.AddAsync(theirs).ConfigureAwait(false);
            return (
                await jobs.UpdateAsync(houseId, open.Id, "new title", "new note").ConfigureAwait(false),
                await jobs.UpdateAsync(houseId, done.Id, "new title", "new note").ConfigureAwait(false),
                await jobs.UpdateAsync(houseId, theirs.Id, "new title", "new note").ConfigureAwait(false),
                (Job[])[.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)]);
        }).ConfigureAwait(true);

        Assert.True(openMatched);
        Assert.False(doneMatched);
        Assert.False(theirsMatched);
        Assert.Equal([open with { Title = "new title", Description = "new note" }, done, theirs], stored);
    }

    [Fact]
    public async Task ClearingDeletesOnlyTheDoneJobsOfTheGivenHouse()
    {
        var houseB = HouseId.New();
        var openInA = new Job(JobId.New(), houseId, "open in A", DateTimeOffset.UnixEpoch.AddHours(1), "note open");
        var doneInA = new Job(JobId.New(), houseId, "done in A", DateTimeOffset.UnixEpoch.AddHours(2), "note done", Done: true);
        var b1 = new Job(JobId.New(), houseB, "B1", DateTimeOffset.UnixEpoch.AddHours(3), "note B1", Done: true);
        var b2 = new Job(JobId.New(), houseB, "B2", DateTimeOffset.UnixEpoch.AddHours(4), "note B2", Done: true);
        var b3 = new Job(JobId.New(), houseB, "B3", DateTimeOffset.UnixEpoch.AddHours(5), "note B3");
        var b4 = new Job(JobId.New(), houseB, "B4", DateTimeOffset.UnixEpoch.AddHours(6), "note B4");
        await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            foreach (var job in new[] { openInA, doneInA, b1, b2, b3, b4 })
            {
                await jobs.AddAsync(job).ConfigureAwait(false);
            }

            return 0;
        }).ConfigureAwait(true);
        Task<Job[]> StoredAsync() => RunAsync<Job[]>(async (_, jobs) =>
            [.. await jobs.ListAsync(houseId).ConfigureAwait(false), .. await jobs.ListAsync(houseB).ConfigureAwait(false)]);

        var cleared = await RunAsync((_, jobs) => jobs.ClearDoneAsync(houseB)).ConfigureAwait(true);
        var afterClearing = await StoredAsync().ConfigureAwait(true);
        var clearedAgain = await RunAsync((_, jobs) => jobs.ClearDoneAsync(houseB)).ConfigureAwait(true);
        var afterClearingAgain = await StoredAsync().ConfigureAwait(true);

        Assert.Equal(2, cleared);
        Assert.Equal([openInA, doneInA, b3, b4], afterClearing);
        Assert.Equal(0, clearedAgain);
        Assert.Equal([openInA, doneInA, b3, b4], afterClearingAgain);
    }

    private Job At(DateTimeOffset created, string title) => new(JobId.New(), houseId, title, created);

    private Task<IReadOnlyList<Job>> AddAndListAsync(params Job[] toAdd) =>
        RunAsync(async (_, jobs) =>
        {
            foreach (var job in toAdd)
            {
                await jobs.AddAsync(job).ConfigureAwait(false);
            }

            return await jobs.ListAsync(houseId).ConfigureAwait(false);
        });

    private ServiceProvider Start()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddStorage(DatabasePath);
        var started = services.BuildServiceProvider();
        started.MigrateAndSeedStorage();
        return started;
    }

    private async Task<T> RunAsync<T>(Func<HouseTodoListDbContext, IJobRepository, Task<T>> action)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        return await action(db, scope.ServiceProvider.GetRequiredService<IJobRepository>()).ConfigureAwait(false);
    }
}
