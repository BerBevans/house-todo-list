using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>
/// The page that changes a job's title and description. The job is named by the route's <c>id</c>, and one the member's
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

    /// <summary>Why the last save was refused because of the title, or null.</summary>
    public string? TitleMessage { get; private set; }

    /// <summary>Why the last save was refused because of the description, or null.</summary>
    public string? DescriptionMessage { get; private set; }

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

        Title = job.Title;
        Description = job.Description;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!TryReadJobId(out var jobId))
        {
            return NotFound();
        }

        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        var result = await editJob.EditAsync(houseId, jobId, Title, Description, cancellationToken).ConfigureAwait(false);
        if (!result.Found)
        {
            return NotFound();
        }

        if (result.Problems.Count == 0)
        {
            return RedirectToPage("/Index");
        }

        TitleMessage = JobMessages.ForTitle(result.Problems);
        DescriptionMessage = JobMessages.ForDescription(result.Problems);
        return Page();
    }

    private bool TryReadJobId(out JobId jobId) => JobId.TryParse(RouteData.Values["id"] as string, out jobId);

    /// <summary>The signed-in member's house. The membership gate has already refused anyone who isn't a member, so there is always one.</summary>
    private async Task<HouseId> HouseOfMemberAsync(CancellationToken cancellationToken) =>
        (await membership.FindMemberAsync(AccessAuthentication.EmailOf(User)!, cancellationToken).ConfigureAwait(false))!.HouseId;
}
