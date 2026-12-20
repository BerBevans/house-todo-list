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
        await db.Jobs.AsNoTracking().Where(j => j.HouseId == houseId).OrderBy(j => j.Created).ThenBy(j => j.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
}
