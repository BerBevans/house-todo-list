namespace HouseTodoList.Core;

/// <summary>Changes the title and description of one of a house's jobs.</summary>
public sealed class EditJob(IJobRepository jobs)
{
    /// <summary>
    /// Looks the job up first, so a job the house doesn't have is not found whatever was typed. Then checks the text
    /// with <see cref="JobText.Check"/> and, when there is no problem, stores the tidied text.
    /// </summary>
    public async Task<EditJobResult> EditAsync(HouseId houseId, JobId jobId, string? title, string? description, CancellationToken cancellationToken = default)
    {
        if (await jobs.FindAsync(houseId, jobId, cancellationToken).ConfigureAwait(false) is null)
        {
            return new EditJobResult(false, []);
        }

        var check = JobText.Check(title, description);
        if (check.Problems.Count > 0)
        {
            return new EditJobResult(true, check.Problems);
        }

        var updated = await jobs.UpdateAsync(houseId, jobId, check.Title, check.Description, cancellationToken).ConfigureAwait(false);
        return new EditJobResult(updated, []);
    }
}

/// <summary>The outcome of editing a job. It was saved when it was found and there are no problems.</summary>
/// <param name="Found">False when the house has no such job.</param>
/// <param name="Problems">Why the text was refused; empty when it was not.</param>
public sealed record EditJobResult(bool Found, IReadOnlyList<JobProblem> Problems);
