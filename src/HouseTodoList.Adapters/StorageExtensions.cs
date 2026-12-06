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
        return services;
    }

    /// <summary>
    /// Creates the database file if it is missing, applies any migrations and makes sure the house exists.
    /// A failure is logged and thrown, so the app does not run without storage.
    /// </summary>
    public static async Task MigrateAndSeedStorageAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        using var scope = services.CreateScope();
        try
        {
            var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            if (!await db.Houses.AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                db.Houses.Add(new House(Guid.NewGuid(), SeededHouseName));
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StorageExtensions));
            LogStorageFailed(logger, DatabasePathKey, ex);
            throw new InvalidOperationException($"The database could not be prepared. Check that the folder in {DatabasePathKey} exists and can be written to.", ex);
        }
    }

    private static readonly Action<ILogger, string, Exception?> LogStorageFailed = LoggerMessage.Define<string>(
        LogLevel.Critical,
        new EventId(1, nameof(LogStorageFailed)),
        "The database could not be prepared. Check that the folder in {Key} exists and can be written to.");
}
