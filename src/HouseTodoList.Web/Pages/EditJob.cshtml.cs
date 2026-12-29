using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>
/// The page that changes a job's title, description and priority. The job is named by the route's <c>id</c>, and one the member's
/// house doesn't have answers 404.
/// </summary>
internal sealed class EditJobModel(HouseMembership membership, IJobRepository jobs, EditJob editJob) : PageModel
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

        var job = await jobs.FindAsync(await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false), jobId, cancellationToken).ConfigureAwait(false);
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
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!TryReadJobId(out var jobId))
        {
            return NotFound();
        }

        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        var result = await editJob.EditAsync(houseId, jobId, Title, Description, Priority, cancellationToken).ConfigureAwait(false);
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
        return Page();
    }

    private PageResult Refuse(string message)
    {
        DoneMessage = message;
        Response.StatusCode = StatusCodes.Status409Conflict;
        return Page();
    }

    private bool TryReadJobId(out JobId jobId) => JobId.TryParse(RouteData.Values["id"] as string, out jobId);

    /// <summary>The signed-in member's house. The membership gate has already refused anyone who isn't a member, so there is always one.</summary>
    private async Task<HouseId> HouseOfMemberAsync(CancellationToken cancellationToken) =>
        (await membership.FindMemberAsync(AccessAuthentication.EmailOf(User)!, cancellationToken).ConfigureAwait(false))!.HouseId;
}
