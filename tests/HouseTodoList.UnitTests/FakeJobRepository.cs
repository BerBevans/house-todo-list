using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

/// <summary>A job repository that keeps its jobs in memory and lists them as the real one does: one house, High, Medium then Low, each oldest first, ties by ID.</summary>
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

    /// <summary>When true, a job is removed as soon as it has been found, so a later update matches nothing.</summary>
    internal bool RemoveWhenFound { get; set; }

    /// <summary>When true, a job is marked done as soon as it has been found, so a later update finds it no longer open.</summary>
    internal bool MarkDoneWhenFound { get; set; }

    /// <summary>Removes a job of any house, for a test to take one away behind the page's back.</summary>
    internal void Remove(JobId jobId)
    {
        lock (jobs)
        {
            jobs.RemoveAll(j => j.Id == jobId);
        }
    }

    public Task<Job?> FindAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            var found = jobs.SingleOrDefault(j => j.HouseId == houseId && j.Id == jobId);
            if (RemoveWhenFound)
            {
                Remove(jobId);
            }

            if (MarkDoneWhenFound && found is not null)
            {
                jobs[jobs.IndexOf(found)] = found with { Done = true };
            }

            return Task.FromResult(found);
        }
    }

    /// <summary>When given, writing a job into an area this no longer holds is refused, as the real one's foreign key does.</summary>
    internal FakeAreaRepository? Areas { get; set; }

    public Task<JobUpdateOutcome> UpdateAsync(HouseId houseId, JobId jobId, string title, string? description, JobPriority? priority = null, AreaChange area = default, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            var index = jobs.FindIndex(j => j.HouseId == houseId && j.Id == jobId && !j.Done);
            if (index < 0)
            {
                return Task.FromResult(JobUpdateOutcome.NotFound);
            }

            if (HasGone(area.AreaId))
            {
                return Task.FromResult(JobUpdateOutcome.AreaGone);
            }

            jobs[index] = jobs[index] with { Title = title, Description = description, Priority = priority ?? jobs[index].Priority, AreaId = area.Replaces ? area.AreaId : jobs[index].AreaId };
            return Task.FromResult(JobUpdateOutcome.Updated);
        }
    }

    private bool HasGone(AreaId? areaId) => areaId is not null && Areas is not null && Areas.Added.All(a => a.Id != areaId);

    public Task<bool> MarkDoneAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            var index = jobs.FindIndex(j => j.HouseId == houseId && j.Id == jobId);
            if (index >= 0)
            {
                jobs[index] = jobs[index] with { Done = true };
            }

            return Task.FromResult(index >= 0);
        }
    }

    public Task<bool> ReopenAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            var index = jobs.FindIndex(j => j.HouseId == houseId && j.Id == jobId);
            if (index >= 0)
            {
                jobs[index] = jobs[index] with { Done = false };
            }

            return Task.FromResult(index >= 0);
        }
    }

    public Task<bool> DeleteAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            return Task.FromResult(jobs.RemoveAll(j => j.HouseId == houseId && j.Id == jobId) > 0);
        }
    }

    public Task<int> ClearDoneAsync(HouseId houseId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            return Task.FromResult(jobs.RemoveAll(j => j.HouseId == houseId && j.Done));
        }
    }

    public Task<bool> AddAsync(Job job, CancellationToken cancellationToken = default)
    {
        if (HasGone(job.AreaId))
        {
            return Task.FromResult(false);
        }

        Add(job);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<Job>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default)
    {
        lock (jobs)
        {
            // JobId has no comparer, so ties are broken by the GUID inside it.
            return Task.FromResult<IReadOnlyList<Job>>([.. jobs.Where(j => j.HouseId == houseId).OrderBy(j => j.Priority).ThenBy(j => j.Created).ThenBy(j => j.Id.Value)]);
        }
    }
}
