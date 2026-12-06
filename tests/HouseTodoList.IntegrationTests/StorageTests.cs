using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HouseTodoList.IntegrationTests;

public sealed class StorageTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;

    private string DatabasePath => Path.Combine(folder, "house-todo.db");

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task TheFirstStartCreatesTheDatabaseAndTheHouse()
    {
        using var provider = await StartAsync(DatabasePath).ConfigureAwait(true);

        Assert.True(File.Exists(DatabasePath));
        var house = Assert.Single(await ReadHousesAsync(provider).ConfigureAwait(true));
        Assert.NotEqual(Guid.Empty, house.Id);
        Assert.Equal("Our house", house.Name);
        Assert.Equal(["20261206154909_CreateHouses"], await AppliedMigrationsAsync(provider).ConfigureAwait(true));
    }

    [Fact]
    public async Task StartingAgainKeepsTheSameHouseAndMigration()
    {
        using var first = await StartAsync(DatabasePath).ConfigureAwait(true);
        var original = Assert.Single(await ReadHousesAsync(first).ConfigureAwait(true));

        using var second = await StartAsync(DatabasePath).ConfigureAwait(true);

        Assert.Equal(original, Assert.Single(await ReadHousesAsync(second).ConfigureAwait(true)));
        Assert.Single(await AppliedMigrationsAsync(second).ConfigureAwait(true));
    }

    [Fact]
    public async Task ARenamedHouseIsReadBackAfterARestart()
    {
        using var first = await StartAsync(DatabasePath).ConfigureAwait(true);
        var original = Assert.Single(await ReadHousesAsync(first).ConfigureAwait(true));
        using (var scope = first.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
            await db.Database.ExecuteSqlRawAsync("UPDATE Houses SET Name = 'Number 12'").ConfigureAwait(true);
        }

        using var second = await StartAsync(DatabasePath).ConfigureAwait(true);

        Assert.Equal(new House(original.Id, "Number 12"), Assert.Single(await ReadHousesAsync(second).ConfigureAwait(true)));
    }

    [Fact]
    public async Task TheRepositoryReturnsTheSeededHouse()
    {
        using var provider = await StartAsync(DatabasePath).ConfigureAwait(true);
        var seeded = Assert.Single(await ReadHousesAsync(provider).ConfigureAwait(true));
        using var scope = provider.CreateScope();

        var house = await scope.ServiceProvider.GetRequiredService<IHouseRepository>().GetHouseAsync().ConfigureAwait(true);

        Assert.Equal(seeded, house);
    }

    [Fact]
    public async Task AFolderThatDoesNotExistStopsStartupWithALoggedErrorAndCreatesNothing()
    {
        var missingFolder = Path.Combine(folder, "missing");
        using var logs = new CollectingLoggerProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => StartAsync(Path.Combine(missingFolder, "house-todo.db"), logs)).ConfigureAwait(true);

        Assert.False(Directory.Exists(missingFolder));
        Assert.Contains(LogLevel.Critical, logs.Levels);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void AMissingDatabasePathIsRejectedNamingTheConfigurationKey(string? path)
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddStorage(path));

        Assert.Contains("Storage:DatabasePath", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(folder));
    }

    [Fact]
    public async Task EveryMigrationRollsBackToAnEmptyDatabaseAndReapplies()
    {
        using var provider = await StartAsync(DatabasePath).ConfigureAwait(true);
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(Migration.InitialDatabase).ConfigureAwait(true);

        Assert.Empty(await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(true));
        await Assert.ThrowsAsync<SqliteException>(() => db.Houses.AnyAsync()).ConfigureAwait(true);

        await migrator.MigrateAsync().ConfigureAwait(true);

        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(true));
    }

    [Fact]
    public void TheDesignTimeFactoryGivesTheToolingASqliteContext()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.True(db.Database.IsSqlite());
        Assert.Contains("design-time.db", db.Database.GetConnectionString(), StringComparison.Ordinal);
    }

    private static async Task<ServiceProvider> StartAsync(string databasePath, ILoggerProvider? logs = null)
    {
        var services = new ServiceCollection().AddLogging(logging =>
        {
            if (logs is not null)
            {
                logging.AddProvider(logs);
            }
        });
        services.AddStorage(databasePath);
        var provider = services.BuildServiceProvider();
        try
        {
            await provider.MigrateAndSeedStorageAsync().ConfigureAwait(true);
            return provider;
        }
        catch
        {
            await provider.DisposeAsync().ConfigureAwait(true);
            throw;
        }
    }

    private static async Task<List<House>> ReadHousesAsync(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>().Houses.AsNoTracking().ToListAsync().ConfigureAwait(true);
    }

    private static async Task<List<string>> AppliedMigrationsAsync(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        return (await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(true)).ToList();
    }

    private sealed class CollectingLoggerProvider : ILoggerProvider
    {
        public List<LogLevel> Levels { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Collector(Levels);

        public void Dispose()
        {
        }

        private sealed class Collector(List<LogLevel> levels) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                levels.Add(logLevel);
        }
    }
}
