using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HouseTodoList.Adapters;

public sealed class AreaRepository(HouseTodoListDbContext db) : IAreaRepository
{
    /// <summary>SQLite's SQLITE_CONSTRAINT_UNIQUE, which a primary or foreign key violation doesn't report.</summary>
    private const int UniqueIndexViolation = 2067;

    public async Task<bool> AddAsync(Area area, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(area);
        var entry = db.Areas.Add(area);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: UniqueIndexViolation })
        {
            // The only unique index on Areas is house and name, so the name is taken.
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<Area>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        await db.Areas.AsNoTracking().Where(a => a.HouseId == houseId).OrderBy(a => a.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
}
