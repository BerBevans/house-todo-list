namespace HouseTodoList.Core;

/// <summary>Adds a job to a house's list from the title and description a member typed and the priority and area they chose.</summary>
public sealed class AddJob(IJobRepository jobs, IAreaRepository areas, TimeProvider clock)
{
    /// <summary>
    /// Checks the title and the description with <see cref="JobText.Check"/>, the priority with
    /// <see cref="PostedPriority.Read"/> and the area with <see cref="PostedArea.TryRead"/> against the house's
    /// areas and, when there is no problem, stores a new job of the house, holding the tidied text, the priority
    /// and the area, created at the clock's time. An area that has gone by the time the job is stored is a problem too.
    /// </summary>
    public async Task<AddJobResult> AddAsync(HouseId houseId, string? title, string? description, string? priority = null, string? area = null, CancellationToken cancellationToken = default)
    {
        var check = JobText.Check(title, description);
        var problems = new List<JobProblem>(check.Problems);
        var chosenPriority = PostedPriority.Read(priority);
        if (chosenPriority is null)
        {
            problems.Add(JobProblem.PriorityInvalid);
        }

        var houseAreas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        if (!PostedArea.TryRead(area, houseAreas, out var areaId))
        {
            problems.Add(JobProblem.AreaInvalid);
        }

        if (problems.Count > 0)
        {
            return new AddJobResult(problems, null);
        }

        // Never null here: a priority that can't be read is one of the problems above.
        var job = new Job(JobId.New(), houseId, check.Title, clock.GetUtcNow(), check.Description, Priority: chosenPriority!.Value, AreaId: areaId);
        return await jobs.AddAsync(job, cancellationToken).ConfigureAwait(false)
            ? new AddJobResult([], job)
            : new AddJobResult([JobProblem.AreaInvalid], null);
    }
}
