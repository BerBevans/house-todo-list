namespace HouseTodoList.Core;

/// <summary>Adds a job to a house's list from the title a member typed.</summary>
public sealed class AddJob(IJobRepository jobs, TimeProvider clock)
{
    /// <summary>
    /// Trims the title, checks it and stores a new job of the house created at the clock's time.
    /// A missing title counts as empty. Characters are counted as a string's length.
    /// </summary>
    public async Task<AddJobResult> AddAsync(HouseId houseId, string? title, CancellationToken cancellationToken = default)
    {
        var trimmed = (title ?? "").Trim();
        if (trimmed.Length == 0)
        {
            return new AddJobResult(AddJobProblem.TitleEmpty, null);
        }

        if (trimmed.Length > Job.TitleMaxLength)
        {
            return new AddJobResult(AddJobProblem.TitleTooLong, null);
        }

        var job = new Job(JobId.New(), houseId, trimmed, clock.GetUtcNow());
        await jobs.AddAsync(job, cancellationToken).ConfigureAwait(false);
        return new AddJobResult(AddJobProblem.None, job);
    }
}
