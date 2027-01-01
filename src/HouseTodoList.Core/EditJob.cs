namespace HouseTodoList.Core;

/// <summary>Changes the title, description, priority and area of one of a house's jobs.</summary>
public sealed class EditJob(IJobRepository jobs, IAreaRepository areas)
{
    /// <summary>
    /// Looks the job up first, so a job the house doesn't have is not found, and a done job is refused, whatever was
    /// typed. Then checks the text with <see cref="JobText.Check"/>, a posted priority with
    /// <see cref="PostedPriority.Read"/> and a posted area with <see cref="PostedArea.TryRead"/> against the house's
    /// areas and, when there is no problem, stores the tidied text, the priority and the area. A null priority or area
    /// means none was posted, so the job keeps its own; an empty area means the whole house. A job marked done in the
    /// meantime is refused too, and so is an area that has gone by the time the job is stored.
    /// </summary>
    public async Task<EditJobResult> EditAsync(HouseId houseId, JobId jobId, string? title, string? description, string? priority = null, string? area = null, CancellationToken cancellationToken = default)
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
        var problems = new List<JobProblem>(check.Problems);
        if (priority is not null && chosen is null)
        {
            problems.Add(JobProblem.PriorityInvalid);
        }

        // TryRead answers "whole house" for null, which here means "leave it", as for the priority.
        var areaChange = default(AreaChange);
        if (area is not null)
        {
            var houseAreas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
            if (PostedArea.TryRead(area, houseAreas, out var areaId))
            {
                areaChange = AreaChange.To(areaId);
            }
            else
            {
                problems.Add(JobProblem.AreaInvalid);
            }
        }

        if (problems.Count > 0)
        {
            var areaToShow = areaChange.Replaces ? areaChange.AreaId : job.AreaId;
            return new EditJobResult(true, problems, PriorityToShow: chosen ?? job.Priority, AreaToShow: areaToShow);
        }

        var outcome = await jobs.UpdateAsync(houseId, jobId, check.Title, check.Description, chosen, areaChange, cancellationToken).ConfigureAwait(false);
        if (outcome == JobUpdateOutcome.Updated)
        {
            return new EditJobResult(true, []);
        }

        if (outcome == JobUpdateOutcome.AreaGone)
        {
            return new EditJobResult(true, [JobProblem.AreaInvalid], PriorityToShow: chosen ?? job.Priority, AreaToShow: job.AreaId);
        }

        var unmatched = await jobs.FindAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        return unmatched is { Done: true } ? new EditJobResult(true, [], Done: true) : new EditJobResult(false, []);
    }
}

/// <summary>The outcome of editing a job. It was saved when it was found, is not done and there are no problems.</summary>
/// <param name="Found">False when the house has no such job.</param>
/// <param name="Problems">Why the text, priority or area was refused; empty when it was not.</param>
/// <param name="Done">True when the job is done, so it was not changed.</param>
/// <param name="PriorityToShow">When there are problems, the priority for the form to show: the posted one if it was valid, otherwise the job's own. Null when there are none.</param>
/// <param name="AreaToShow">When there are problems, the area for the form to show: the posted one if it was valid and had not gone when the job was stored, otherwise the job's own, which may itself have gone. Null means the whole house.</param>
public sealed record EditJobResult(bool Found, IReadOnlyList<JobProblem> Problems, bool Done = false, JobPriority? PriorityToShow = null, AreaId? AreaToShow = null);
