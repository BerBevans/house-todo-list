namespace HouseTodoList.Core;

/// <summary>Adds a job to a house's list from the title and description a member typed.</summary>
public sealed class AddJob(IJobRepository jobs, TimeProvider clock)
{
    /// <summary>
    /// Trims the title and the description, checks both and stores a new job of the house created at the clock's time.
    /// A missing title counts as empty and a missing or empty description means none. Line breaks in the description
    /// become <c>\n</c> before it is counted and stored. Characters are counted as a string's length.
    /// Both fields are checked, so the result can hold a title problem and a description problem together.
    /// </summary>
    public async Task<AddJobResult> AddAsync(HouseId houseId, string? title, string? description, CancellationToken cancellationToken = default)
    {
        var trimmedTitle = (title ?? "").Trim();
        var trimmedDescription = (description ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();

        var problems = new List<AddJobProblem>();
        if (trimmedTitle.Length == 0)
        {
            problems.Add(AddJobProblem.TitleEmpty);
        }
        else if (trimmedTitle.Length > Job.TitleMaxLength)
        {
            problems.Add(AddJobProblem.TitleTooLong);
        }

        if (trimmedDescription.Length > Job.DescriptionMaxLength)
        {
            problems.Add(AddJobProblem.DescriptionTooLong);
        }

        if (problems.Count > 0)
        {
            return new AddJobResult(problems, null);
        }

        var job = new Job(JobId.New(), houseId, trimmedTitle, clock.GetUtcNow(), trimmedDescription.Length == 0 ? null : trimmedDescription);
        await jobs.AddAsync(job, cancellationToken).ConfigureAwait(false);
        return new AddJobResult([], job);
    }
}
