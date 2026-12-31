using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.IntegrationTests;

public sealed class IdStorageTests : IDisposable
{
    private const string HouseGuidText = "3F2504E0-4F89-11D3-9A0C-0305E82C3301";
    private const string MemberGuidText = "9B2D8C1A-7E64-4D0B-8F35-1A6C4E9D2B70";

    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;

    private string DatabasePath => Path.Combine(folder, "house-todo.db");

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task IdsAreReadBackEqualAndTheLookupsFindTheSameRows()
    {
        using var provider = Start();
        var house = new House(new HouseId(Guid.Parse(HouseGuidText)), "Number 12");
        var alex = new Member(new MemberId(Guid.Parse(MemberGuidText)), house.Id, "alex@example.com", MemberRole.Owner);
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
            db.Houses.Add(house);
            await db.SaveChangesAsync().ConfigureAwait(true);
            await scope.ServiceProvider.GetRequiredService<IMemberRepository>().AddAsync(alex).ConfigureAwait(true);
        }

        using var readScope = provider.CreateScope();
        var members = readScope.ServiceProvider.GetRequiredService<IMemberRepository>();
        var readDb = readScope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();

        Assert.Equal(house, await readDb.Houses.AsNoTracking().SingleAsync(h => h.Id == house.Id).ConfigureAwait(true));
        Assert.Equal(alex, await members.FindByEmailAsync(house.Id, "alex@example.com").ConfigureAwait(true));
        Assert.Equal([alex], await members.ListAsync(house.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task IdsAreStoredAsUpperCaseGuidTextInTextColumns()
    {
        using var provider = Start();
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
            var houseId = new HouseId(Guid.Parse(HouseGuidText));
            db.Houses.Add(new House(houseId, "Number 12"));
            await db.SaveChangesAsync().ConfigureAwait(true);
            await scope.ServiceProvider.GetRequiredService<IMemberRepository>()
                .AddAsync(new Member(new MemberId(Guid.Parse(MemberGuidText)), houseId, "alex@example.com", MemberRole.Owner)).ConfigureAwait(true);
        }

        using var raw = OpenDatabase();

        Assert.Equal([MemberGuidText], await raw.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM Members").ToListAsync().ConfigureAwait(true));
        Assert.Equal([HouseGuidText], await raw.Database.SqlQueryRaw<string>("SELECT HouseId AS Value FROM Members").ToListAsync().ConfigureAwait(true));
        Assert.Equal([HouseGuidText], await raw.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM Houses WHERE Name = 'Number 12'").ToListAsync().ConfigureAwait(true));
        Assert.Equal(["text"], await raw.Database.SqlQueryRaw<string>("SELECT typeof(Id) AS Value FROM Houses WHERE Name = 'Number 12'").ToListAsync().ConfigureAwait(true));
        Assert.Equal(["text"], await raw.Database.SqlQueryRaw<string>("SELECT typeof(Id) AS Value FROM Members").ToListAsync().ConfigureAwait(true));
        Assert.Equal(["text"], await raw.Database.SqlQueryRaw<string>("SELECT typeof(HouseId) AS Value FROM Members").ToListAsync().ConfigureAwait(true));
    }

    [Fact]
    public async Task AnExistingDatabaseIsReadableWithNoDataChange()
    {
        using (var db = new HouseTodoListDbContext(new DbContextOptionsBuilder<HouseTodoListDbContext>().UseSqlite(ConnectionString).Options))
        {
            await db.Database.MigrateAsync().ConfigureAwait(true);
            await db.Database.ExecuteSqlRawAsync($"INSERT INTO Houses (Id, Name) VALUES ('{HouseGuidText}', 'Number 12')").ConfigureAwait(true);
            await db.Database.ExecuteSqlRawAsync(
                $"INSERT INTO Members (Id, HouseId, Email, Role) VALUES ('{MemberGuidText}', '{HouseGuidText}', 'alex@example.com', 'Owner')").ConfigureAwait(true);
        }

        using var provider = Start();
        using var scope = provider.CreateScope();

        var found = await scope.ServiceProvider.GetRequiredService<IMemberRepository>()
            .FindByEmailAsync(new HouseId(Guid.Parse(HouseGuidText)), "alex@example.com").ConfigureAwait(true);

        Assert.NotNull(found);
        Assert.Equal(new MemberId(Guid.Parse(MemberGuidText)), found.Id);
        Assert.Equal(new HouseId(Guid.Parse(HouseGuidText)), found.HouseId);
        using var raw = OpenDatabase();
        Assert.Equal([HouseGuidText], await raw.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM Houses").ToListAsync().ConfigureAwait(true));
        Assert.Equal([MemberGuidText], await raw.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM Members").ToListAsync().ConfigureAwait(true));
        Assert.Equal([HouseGuidText], await raw.Database.SqlQueryRaw<string>("SELECT HouseId AS Value FROM Members").ToListAsync().ConfigureAwait(true));
        Assert.Equal(
            ["20261206154909_CreateHouses", "20261206173803_CreateMembers", "20261220071431_CreateJobs", "20261220173338_AddJobDescription", "20261224102743_AddJobDone", "20261229133100_AddJobPriority", "20261230090932_CreateAreas", "20261231151558_AddJobArea"],
            await raw.Database.GetAppliedMigrationsAsync().ConfigureAwait(true));
    }

    [Fact]
    public void TheModelHasNoPendingChangesAgainstTheMigrations()
    {
        using var db = new HouseTodoListDbContext(new DbContextOptionsBuilder<HouseTodoListDbContext>().UseSqlite(ConnectionString).Options);

        Assert.False(db.Database.HasPendingModelChanges());
    }

    private string ConnectionString => new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString();

    private ServiceProvider Start()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddStorage(DatabasePath);
        var provider = services.BuildServiceProvider();
        provider.MigrateAndSeedStorage();
        return provider;
    }

    private HouseTodoListDbContext OpenDatabase() => new(new DbContextOptionsBuilder<HouseTodoListDbContext>().UseSqlite(ConnectionString).Options);
}
