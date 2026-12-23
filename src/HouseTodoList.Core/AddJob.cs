namespace HouseTodoList.Core;

/// <summary>Adds a job to a house's list from the title and description a member typed.</summary>
public sealed class AddJob(IJobRepository jobs, TimeProvider clock)
{
    /// <summary>
    /// Checks the title and the description with <see cref="JobText.Check"/> and, when there is no problem,
    /// stores a new job of the house, holding the tidied text, created at the clock's time.
    /// </summary>
    public async Task<AddJobResult> AddAsync(HouseId houseId, string? title, string? description, CancellationToken cancellationToken = default)
    {
        var check = JobText.Check(title, description);
        if (check.Problems.Count > 0)
        {
            return new AddJobResult(check.Problems, null);
        }

        var job = new Job(JobId.New(), houseId, check.Title, clock.GetUtcNow(), check.Description);
        await jobs.AddAsync(job, cancellationToken).ConfigureAwait(false);
        return new AddJobResult([], job);
    }
}
