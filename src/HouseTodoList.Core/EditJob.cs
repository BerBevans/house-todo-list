namespace HouseTodoList.Core;

/// <summary>Changes the title, description and priority of one of a house's jobs.</summary>
public sealed class EditJob(IJobRepository jobs)
{
    /// <summary>
    /// Looks the job up first, so a job the house doesn't have is not found, and a done job is refused, whatever was
    /// typed. Then checks the text with <see cref="JobText.Check"/> and a posted priority with
    /// <see cref="PostedPriority.Read"/> and, when there is no problem, stores the tidied text and the priority. A null
    /// priority means none was posted, so the job keeps its own. A job marked done in the meantime is refused too.
    /// </summary>
    public async Task<EditJobResult> EditAsync(HouseId houseId, JobId jobId, string? title, string? description, string? priority = null, CancellationToken cancellationToken = default)
    {
        var job = await jobs.FindAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            return new EditJobResult(false, []);
        }

        if (job.Done)
        {
            return new EditJobResult(true, [], Done: true);
        }

        var check = JobText.Check(title, description);
        // Read answers Medium for null, which here means "leave it", so null is told apart first.
        var chosen = priority is null ? null : PostedPriority.Read(priority);
        IReadOnlyList<JobProblem> problems = priority is not null && chosen is null
            ? [.. check.Problems, JobProblem.PriorityInvalid]
            : check.Problems;
        if (problems.Count > 0)
        {
            return new EditJobResult(true, problems, PriorityToShow: chosen ?? job.Priority);
        }

        if (await jobs.UpdateAsync(houseId, jobId, check.Title, check.Description, chosen, cancellationToken).ConfigureAwait(false))
        {
            return new EditJobResult(true, []);
        }

        var unmatched = await jobs.FindAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        return unmatched is { Done: true } ? new EditJobResult(true, [], Done: true) : new EditJobResult(false, []);
    }
}

/// <summary>The outcome of editing a job. It was saved when it was found, is not done and there are no problems.</summary>
/// <param name="Found">False when the house has no such job.</param>
/// <param name="Problems">Why the text or priority was refused; empty when it was not.</param>
/// <param name="Done">True when the job is done, so it was not changed.</param>
/// <param name="PriorityToShow">When there are problems, the priority for the form to show: the posted one if it was valid, otherwise the job's own. Null when there are none.</param>
public sealed record EditJobResult(bool Found, IReadOnlyList<JobProblem> Problems, bool Done = false, JobPriority? PriorityToShow = null);
