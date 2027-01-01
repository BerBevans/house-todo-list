using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>
/// The page that changes a job's title, description, priority and area. The job is named by the route's <c>id</c>, and one the member's
/// house doesn't have answers 404.
/// </summary>
internal sealed class EditJobModel(HouseMembership membership, IJobRepository jobs, IAreaRepository areas, EditJob editJob) : PageModel
{
    /// <summary>The "Title" field: the job's title, or what the member typed when the edit is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Title { get; set; }

    /// <summary>The "Description (optional)" field: the job's description, or what the member typed when the edit is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Description { get; set; }

    /// <summary>What "Priority" posted: null when the form had no such field, and an empty value stays empty so that it is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Priority { get; set; }

    /// <summary>The priority the dropdown shows selected: the job's own, or the posted one when a refused save posted a valid one.</summary>
    public JobPriority SelectedPriority { get; private set; }

    /// <summary>Why the last save was refused because of the priority, or null.</summary>
    public string? PriorityMessage { get; private set; }

    /// <summary>What "Area" posted: null when the form had no such field, and an empty value stays empty.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Area { get; set; }

    /// <summary>The member's house's areas, which the dropdown offers after "Whole house".</summary>
    public IReadOnlyList<Area> Areas { get; private set; } = [];

    /// <summary>
    /// The area the dropdown shows selected, or null for "Whole house": the job's own, or the posted one when a refused save
    /// posted a valid one that had not gone. After a refused save, an area no longer in <see cref="Areas"/> is "Whole house".
    /// </summary>
    public AreaId? SelectedArea { get; private set; }

    /// <summary>Why the last save was refused because of the area, or null.</summary>
    public string? AreaMessage { get; private set; }

    /// <summary>Why the last save was refused because of the title, or null.</summary>
    public string? TitleMessage { get; private set; }

    /// <summary>Why the last save was refused because of the description, or null.</summary>
    public string? DescriptionMessage { get; private set; }

    /// <summary>Why the job can't be edited because it is done, or null. The page shows no form when this is set.</summary>
    public string? DoneMessage { get; private set; }

    private const string JobIsDone = "This job is done. Bring it back from the list to edit it.";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!TryReadJobId(out var jobId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var job = await jobs.FindAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        if (job is null)
        {
            return NotFound();
        }

        if (job.Done)
        {
            return Refuse(JobIsDone);
        }

        Title = job.Title;
        Description = job.Description;
        SelectedPriority = job.Priority;
        SelectedArea = job.AreaId;
        Areas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!TryReadJobId(out var jobId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var result = await editJob.EditAsync(houseId, jobId, Title, Description, Priority, Area, cancellationToken).ConfigureAwait(false);
        if (!result.Found)
        {
            return NotFound();
        }

        if (result.Done)
        {
            return Refuse($"{JobIsDone} Nothing was saved.");
        }

        // Only a refused save has a priority to show.
        if (result.PriorityToShow is not { } priorityToShow)
        {
            return RedirectToPage("/Index");
        }

        TitleMessage = JobMessages.ForTitle(result.Problems);
        DescriptionMessage = JobMessages.ForDescription(result.Problems);
        PriorityMessage = JobMessages.ForInvalidPriority(result.Problems);
        SelectedPriority = priorityToShow;
        AreaMessage = JobMessages.ForInvalidArea(result.Problems);
        Areas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        SelectedArea = Areas.Any(area => area.Id == result.AreaToShow) ? result.AreaToShow : null;
        return Page();
    }

    private PageResult Refuse(string message)
    {
        DoneMessage = message;
        Response.StatusCode = StatusCodes.Status409Conflict;
        return Page();
    }

    private bool TryReadJobId(out JobId jobId) => JobId.TryParse(RouteData.Values["id"] as string, out jobId);
}
