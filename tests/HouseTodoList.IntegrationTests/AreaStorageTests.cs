using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.IntegrationTests;

public sealed partial class AreaStorageTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private readonly HouseId houseId;
    private ServiceProvider provider;

    public AreaStorageTests()
    {
        provider = Start();
        using var scope = provider.CreateScope();
        houseId = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>().Houses.Single().Id;
    }

    private string ConnectionString => ConnectionTo("house-todo.db");

    public void Dispose()
    {
        provider.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task AnAddedAreaIsStoredAndListed()
    {
        var area = new Area(AreaId.New(), houseId, "Bathroom 2");

        var (added, listed) = await RunAsync(async (_, areas) =>
            (await areas.AddAsync(area).ConfigureAwait(false), await areas.ListAsync(houseId).ConfigureAwait(false))).ConfigureAwait(true);

        Assert.True(added);
        Assert.Equal([area], listed);
    }

    [Fact]
    public async Task ANameThatDiffersOnlyInAToZCaseIsTakenAndALaterAddStillWorks()
    {
        await AddAsync(houseId, "Garden").ConfigureAwait(true);

        var (results, listed) = await RunAsync(async (_, areas) =>
        {
            bool[] added =
            [
                await areas.AddAsync(new Area(AreaId.New(), houseId, "GARDEN")).ConfigureAwait(false),
                await areas.AddAsync(new Area(AreaId.New(), houseId, "garden")).ConfigureAwait(false),
                await areas.AddAsync(new Area(AreaId.New(), houseId, "Shed")).ConfigureAwait(false),
            ];
            return (added, await areas.ListAsync(houseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal([false, false, true], results);
        Assert.Equal(["Garden", "Shed"], listed.Select(a => a.Name));
    }

    [Fact]
    public async Task NamesThatDifferInTheCaseOfOtherCharactersAreBothKept()
    {
        await AddAsync(houseId, "Études").ConfigureAwait(true);

        var added = await AddAsync(houseId, "études").ConfigureAwait(true);

        Assert.True(added);
        Assert.Equal(["Études", "études"], await NamesAsync(houseId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AreasAreListedByNameWithAToZFoldedToLowerCase()
    {
        await AddAsync(houseId, "Zebra room").ConfigureAwait(true);
        await AddAsync(houseId, "attic").ConfigureAwait(true);
        await AddAsync(houseId, "_Shed").ConfigureAwait(true);

        var names = await NamesAsync(houseId).ConfigureAwait(true);

        Assert.Equal(["_Shed", "attic", "Zebra room"], names);
    }

    [Fact]
    public async Task EachHouseKeepsItsOwnAreasAndNames()
    {
        var ours = new Area(AreaId.New(), houseId, "Garden");
        var theirs = new Area(AreaId.New(), HouseId.New(), "Garden");

        var (added, listed, theirList) = await RunAsync(async (db, areas) =>
        {
            db.Houses.Add(new House(theirs.HouseId, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await areas.AddAsync(ours).ConfigureAwait(false);
            return (
                await areas.AddAsync(theirs).ConfigureAwait(false),
                await areas.ListAsync(houseId).ConfigureAwait(false),
                await areas.ListAsync(theirs.HouseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.True(added);
        Assert.Equal([ours], listed);
        Assert.Equal([theirs], theirList);
    }

    [Fact]
    public async Task ASecondAddThatLosesTheRaceIsReportedAsTaken()
    {
        var winner = new Area(AreaId.New(), houseId, "Pantry");
        using var scope = provider.CreateScope();
        var first = scope.ServiceProvider.GetRequiredService<IAreaRepository>();
        var interceptor = new BeforeSaving(() => first.AddAsync(winner));
        using var db = new HouseTodoListDbContext(
            new DbContextOptionsBuilder<HouseTodoListDbContext>().UseSqlite(ConnectionString).AddInterceptors(interceptor).Options);

        var added = await new AreaRepository(db).AddAsync(new Area(AreaId.New(), houseId, "Pantry")).ConfigureAwait(true);

        Assert.True(interceptor.Result);
        Assert.False(added);
        Assert.Equal([winner], await RunAsync((_, areas) => areas.ListAsync(houseId)).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAreaOfAHouseThatDoesNotExistThrowsAndIsNotStored()
    {
        var area = new Area(AreaId.New(), HouseId.New(), "Loft");

        await Assert.ThrowsAsync<DbUpdateException>(() => RunAsync((_, areas) => areas.AddAsync(area))).ConfigureAwait(true);

        Assert.Equal(0, await RunAsync((db, _) => db.Areas.CountAsync()).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAreaReusingAnIdThrowsRatherThanReportingTheNameAsTaken()
    {
        var area = new Area(AreaId.New(), houseId, "Loft");
        await RunAsync((_, areas) => areas.AddAsync(area)).ConfigureAwait(true);

        await Assert.ThrowsAsync<DbUpdateException>(() => RunAsync((_, areas) => areas.AddAsync(area with { Name = "Cellar" }))).ConfigureAwait(true);

        Assert.Equal(["Loft"], await NamesAsync(houseId).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheAreasMigrationOnlyAddsTheAreasTableAndRollsBackAndReapplies()
    {
        var connectionString = ConnectionTo("migrated.db");
        using var db = new HouseTodoListDbContext(new DbContextOptionsBuilder<HouseTodoListDbContext>().UseSqlite(connectionString).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddJobPriority").ConfigureAwait(true);
        var before = await SchemaRecord.ReadAsync(connectionString).ConfigureAwait(true);

        await migrator.MigrateAsync("CreateAreas").ConfigureAwait(true);
        var applied = await SchemaRecord.ReadAsync(connectionString).ConfigureAwait(true);
        var sql = await db.Database.SqlQueryRaw<string>("SELECT sql AS Value FROM sqlite_master WHERE name = 'Areas'").ToListAsync().ConfigureAwait(true);
        await migrator.MigrateAsync(Migration.InitialDatabase).ConfigureAwait(true);
        var rolledBack = await SchemaRecord.ReadAsync(connectionString).ConfigureAwait(true);
        await migrator.MigrateAsync().ConfigureAwait(true);
        var reapplied = await SchemaRecord.ReadAsync(connectionString).ConfigureAwait(true);

        string[] added =
        [
            "table Areas",
            "column Areas.Id TEXT notnull=1 default=none pk=1",
            "column Areas.HouseId TEXT notnull=1 default=none pk=0",
            "column Areas.Name TEXT notnull=1 default=none pk=0",
            "foreign key Areas.HouseId to Houses.Id seq=0 update=NO ACTION delete=CASCADE match=NONE",
            "index Areas.IX_Areas_HouseId_Name unique=1 origin=c partial=0 column 0=HouseId",
            "index Areas.IX_Areas_HouseId_Name unique=1 origin=c partial=0 column 1=Name",
            "index Areas.sqlite_autoindex_Areas_1 unique=1 origin=pk partial=0 column 0=Id",
        ];
        Assert.Equal(before.Concat(added).Order(StringComparer.Ordinal), applied);
        Assert.Matches("\"Name\" TEXT[^,]* COLLATE NOCASE", Assert.Single(sql));
        Assert.DoesNotContain("table Areas", rolledBack);
        Assert.Contains("table Areas", reapplied);
    }

    [Fact]
    public async Task AnAreaSurvivesARestartAndTheMigrationIsNotAppliedAgain()
    {
        var area = new Area(AreaId.New(), houseId, "Kitchen");
        await RunAsync((_, areas) => areas.AddAsync(area)).ConfigureAwait(true);
        await provider.DisposeAsync().ConfigureAwait(true);

        provider = Start();
        var (listed, migrations) = await RunAsync(async (db, areas) =>
            (await areas.ListAsync(houseId).ConfigureAwait(false), await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(false))).ConfigureAwait(true);

        Assert.Equal([area], listed);
        Assert.Single(migrations, m => m.EndsWith("_CreateAreas", StringComparison.Ordinal));
    }

    private string ConnectionTo(string file) =>
        new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, file), Pooling = false }.ToString();

    private ServiceProvider Start()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddStorage(Path.Combine(folder, "house-todo.db"));
        var started = services.BuildServiceProvider();
        started.MigrateAndSeedStorage();
        return started;
    }

    private Task<bool> AddAsync(HouseId house, string name) =>
        RunAsync((_, areas) => areas.AddAsync(new Area(AreaId.New(), house, name)));

    private async Task<IEnumerable<string>> NamesAsync(HouseId house) =>
        (await RunAsync((_, areas) => areas.ListAsync(house)).ConfigureAwait(false)).Select(a => a.Name);

    private async Task<T> RunAsync<T>(Func<HouseTodoListDbContext, IAreaRepository, Task<T>> action)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        return await action(db, scope.ServiceProvider.GetRequiredService<IAreaRepository>()).ConfigureAwait(false);
    }

    /// <summary>Runs an add just before the context it watches saves, and keeps what that add returned.</summary>
    private sealed class BeforeSaving(Func<Task<bool>> add) : SaveChangesInterceptor
    {
        public bool Result { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Result = await add().ConfigureAwait(false);
            return result;
        }
    }
}
