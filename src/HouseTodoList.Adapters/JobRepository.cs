using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore;

namespace HouseTodoList.Adapters;

public sealed class JobRepository(HouseTodoListDbContext db) : IJobRepository
{
    public async Task AddAsync(Job job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        db.Jobs.Add(job);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Job>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        await db.Jobs.AsNoTracking().Where(j => j.HouseId == houseId).OrderBy(j => j.Priority).ThenBy(j => j.Created).ThenBy(j => j.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<Job?> FindAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default) =>
        await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.HouseId == houseId && j.Id == jobId, cancellationToken).ConfigureAwait(false);

    public async Task<bool> UpdateAsync(HouseId houseId, JobId jobId, string title, string? description, JobPriority? priority = null, AreaChange area = default, CancellationToken cancellationToken = default) =>
        await db.Jobs.Where(j => j.HouseId == houseId && j.Id == jobId && !j.Done)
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
            .ConfigureAwait(false) > 0;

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
