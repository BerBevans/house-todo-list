using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

/// <summary>A job repository that keeps its jobs in memory and lists them as the real one does: one house, oldest first, ties by ID.</summary>
internal sealed class FakeJobRepository : IJobRepository
{
    private readonly List<Job> jobs = [];

    /// <summary>Adds a job of any house, before or after the app starts.</summary>
    internal void Add(Job job)
    {
        lock (jobs)
        {
            jobs.Add(job);
        }
    }

    public Task AddAsync(Job job, CancellationToken cancellationToken = default)
    {
        Add(job);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Job>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            // JobId has no comparer, so ties are broken by the GUID inside it.
            return Task.FromResult<IReadOnlyList<Job>>([.. jobs.Where(j => j.HouseId == houseId).OrderBy(j => j.Created).ThenBy(j => j.Id.Value)]);
        }
    }
}
