namespace HouseTodoList.Core;

/// <summary>Reads and writes a house's jobs. Every query is scoped to one house (ADR 0005).</summary>
public interface IJobRepository
{
    /// <summary>Stores a job. False only when the area it names has gone; any other storage failure throws.</summary>
    Task<bool> AddAsync(Job job, CancellationToken cancellationToken = default);

    /// <summary>Lists the house's jobs, High priority first, then Medium, then Low; within a priority, oldest first, with jobs created at the same time ordered by ID.</summary>
    Task<IReadOnlyList<Job>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default);

    /// <summary>The house's job with this ID, or null when the house has none.</summary>
    Task<Job?> FindAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the title and description of the house's open job with this ID, its priority too when one is given,
    /// and its area as <paramref name="area"/> says. Nothing is changed when the house has no open job with it, or when
    /// the area to write has gone.
    /// </summary>
    Task<JobUpdateOutcome> UpdateAsync(HouseId houseId, JobId jobId, string title, string? description, JobPriority? priority = null, AreaChange area = default, CancellationToken cancellationToken = default);

    /// <summary>Marks the house's job with this ID done, whether or not it already is. False when the house has none.</summary>
    Task<bool> MarkDoneAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default);

    /// <summary>Makes the house's job with this ID open, whether or not it already is. False when the house has none.</summary>
    Task<bool> ReopenAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default);

    /// <summary>Deletes the house's job with this ID. False when the house has none.</summary>
    Task<bool> DeleteAsync(HouseId houseId, JobId jobId, CancellationToken cancellationToken = default);

    /// <summary>Deletes every done job of the house, and says how many there were.</summary>
    Task<int> ClearDoneAsync(HouseId houseId, CancellationToken cancellationToken = default);
}

/// <summary>What came of asking the repository to update a job.</summary>
public enum JobUpdateOutcome
{
    /// <summary>The changes were stored.</summary>
    Updated,

    /// <summary>The house has no open job with the ID.</summary>
    NotFound,

    /// <summary>The area to write has gone.</summary>
    AreaGone,
}
