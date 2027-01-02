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

    public async Task<AreaRenameOutcome> RenameAsync(HouseId houseId, AreaId areaId, string name, CancellationToken cancellationToken = default)
    {
        try
        {
            var renamed = await db.Areas.Where(a => a.HouseId == houseId && a.Id == areaId)
                .ExecuteUpdateAsync(set => set.SetProperty(a => a.Name, name), cancellationToken)
                .ConfigureAwait(false);
            return renamed > 0 ? AreaRenameOutcome.Renamed : AreaRenameOutcome.NotFound;
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == UniqueIndexViolation)
        {
            // ExecuteUpdate doesn't wrap the failure in a DbUpdateException, as saving does.
            return AreaRenameOutcome.NameTaken;
        }
    }

    public async Task<bool> DeleteAsync(HouseId houseId, AreaId areaId, CancellationToken cancellationToken = default) =>
        await db.Areas.Where(a => a.HouseId == houseId && a.Id == areaId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;

    public async Task<IReadOnlyList<Area>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        await db.Areas.AsNoTracking().Where(a => a.HouseId == houseId).OrderBy(a => a.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
}
