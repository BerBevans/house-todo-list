using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HouseTodoList.Adapters;

/// <summary>Registers, migrates and seeds the app's storage (ADR 0002).</summary>
public static class StorageExtensions
{
    /// <summary>The configuration key the database path comes from.</summary>
    public const string DatabasePathKey = "Storage:DatabasePath";

    /// <summary>The name of the house created on first start.</summary>
    internal const string SeededHouseName = "Our house";

    /// <summary>Registers the database file at <paramref name="databasePath"/> and the repositories.</summary>
    public static IServiceCollection AddStorage(this IServiceCollection services, string? databasePath)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new InvalidOperationException($"The database path is not set. Set the configuration key {DatabasePathKey}.");
        }

        var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
        services.AddDbContext<HouseTodoListDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IHouseRepository, HouseRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IAreaRepository, AreaRepository>();
        return services;
    }

    /// <summary>
    /// Creates the database file if it is missing, applies any migrations and makes sure the house exists.
    /// Synchronous, because it runs once while the app is built. A failure is logged with the database's
    /// full path and thrown, so the app does not run without storage.
    /// </summary>
    public static void MigrateAndSeedStorage(this IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        var fullPath = Path.GetFullPath(new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource);
        try
        {
            db.Database.Migrate();
            if (!db.Houses.Any())
            {
                db.Houses.Add(new House(HouseId.New(), SeededHouseName));
                db.SaveChanges();
            }
        }
        catch (Exception ex)
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StorageExtensions));
            LogStorageFailed(logger, fullPath, DatabasePathKey, ex);
            throw new InvalidOperationException(
                $"The database at {fullPath} (from {DatabasePathKey}) could not be created, migrated or seeded. The inner exception says why.", ex);
        }
    }

    private static readonly Action<ILogger, string, string, Exception?> LogStorageFailed = LoggerMessage.Define<string, string>(
        LogLevel.Critical,
        new EventId(1, nameof(LogStorageFailed)),
        "The database at {DatabasePath} (from {Key}) could not be created, migrated or seeded.");
}
