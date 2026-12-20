namespace HouseTodoList.Core;

/// <summary>Reads and writes a house's jobs. Every query is scoped to one house (ADR 0005).</summary>
public interface IJobRepository
{
    /// <summary>Stores a job.</summary>
    Task AddAsync(Job job, CancellationToken cancellationToken = default);

    /// <summary>Lists the house's jobs, oldest first, with jobs created at the same time ordered by ID.</summary>
    Task<IReadOnlyList<Job>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default);
}
