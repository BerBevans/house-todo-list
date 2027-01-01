using HouseTodoList.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HouseTodoList.Adapters;

public sealed class JobRepository(HouseTodoListDbContext db) : IJobRepository
{
    /// <summary>SQLite's SQLITE_CONSTRAINT_FOREIGNKEY. A job's only foreign keys are its house and its area.</summary>
    private const int ForeignKeyViolation = 787;

    public async Task<bool> AddAsync(Job job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        var entry = db.Jobs.Add(job);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (job.AreaId is not null && ex.InnerException is SqliteException { SqliteExtendedErrorCode: ForeignKeyViolation })
        {
            // The house is the signed-in member's, so it is the area that has gone.
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<Job>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        await db.Jobs.AsNoTracking().Where(j => j.HouseId == houseId).OrderBy(j => j.Priority).ThenBy(j => j.Created).ThenBy(j => j.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<Job?> FindAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default) =>
        await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.HouseId == houseId && j.Id == jobId, cancellationToken).ConfigureAwait(false);

    public async Task<JobUpdateOutcome> UpdateAsync(HouseId houseId, JobId jobId, string title, string? description, JobPriority? priority = null, AreaChange area = default, CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await db.Jobs.Where(j => j.HouseId == houseId && j.Id == jobId && !j.Done)
                .ExecuteUpdateAsync(
                    set =>
                    {
                        set.SetProperty(j => j.Title, title).SetProperty(j => j.Description, description);
                        if (priority is { } chosen)
                        {
                            set.SetProperty(j => j.Priority, chosen);
                        }

                        if (area.Replaces)
                        {
                            set.SetProperty(j => j.AreaId, area.AreaId);
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            return updated > 0 ? JobUpdateOutcome.Updated : JobUpdateOutcome.NotFound;
        }
        catch (SqliteException ex) when (area.AreaId is not null && ex.SqliteExtendedErrorCode == ForeignKeyViolation)
        {
            // ExecuteUpdate doesn't wrap the failure in a DbUpdateException, as saving does.
            return JobUpdateOutcome.AreaGone;
        }
    }

    public async Task<bool> MarkDoneAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default) =>
        await db.Jobs.Where(j => j.HouseId == houseId && j.Id == jobId)
            .ExecuteUpdateAsync(set => set.SetProperty(j => j.Done, true), cancellationToken)
            .ConfigureAwait(false) > 0;

    public async Task<bool> ReopenAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default) =>
        await db.Jobs.Where(j => j.HouseId == houseId && j.Id == jobId)
            .ExecuteUpdateAsync(set => set.SetProperty(j => j.Done, false), cancellationToken)
            .ConfigureAwait(false) > 0;

    public async Task<bool> DeleteAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default) =>
        await db.Jobs.Where(j => j.HouseId == houseId && j.Id == jobId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;

    public async Task<int> ClearDoneAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        await db.Jobs.Where(j => j.HouseId == houseId && j.Done).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
}
