namespace HouseTodoList.Core;

/// <summary>Adds a job to a house's list from the title and description a member typed and the priority they chose.</summary>
public sealed class AddJob(IJobRepository jobs, TimeProvider clock)
{
    /// <summary>
    /// Checks the title and the description with <see cref="JobText.Check"/> and the priority with
    /// <see cref="PostedPriority.Read"/> and, when there is no problem, stores a new job of the house,
    /// holding the tidied text and the priority, created at the clock's time.
    /// </summary>
    public async Task<AddJobResult> AddAsync(HouseId houseId, string? title, string? description, string? priority = null, CancellationToken cancellationToken = default)
    {
        var check = JobText.Check(title, description);
        var chosen = PostedPriority.Read(priority);
        IReadOnlyList<JobProblem> problems = chosen is null ? [.. check.Problems, JobProblem.PriorityInvalid] : check.Problems;
        if (problems.Count > 0)
        {
            return new AddJobResult(problems, null);
        }

        var job = new Job(JobId.New(), houseId, check.Title, clock.GetUtcNow(), check.Description, Priority: chosen!.Value);
        await jobs.AddAsync(job, cancellationToken).ConfigureAwait(false);
        return new AddJobResult([], job);
    }
}
