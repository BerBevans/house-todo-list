using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>The home page: the house's jobs, each with a button that deletes it, and a form that adds one.</summary>
internal sealed class IndexModel(HouseMembership membership, IJobRepository jobs, AddJob addJob) : PageModel
{
    /// <summary>What the member typed in "Title", kept as typed when the add is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Title { get; set; }

    /// <summary>What the member typed in "Description (optional)", kept as typed when the add is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Description { get; set; }

    /// <summary>The member's house's jobs, oldest first.</summary>
    public IReadOnlyList<Job> Jobs { get; private set; } = [];

    /// <summary>Why the last add was refused because of the title, or null.</summary>
    public string? TitleMessage { get; private set; }

    /// <summary>Why the last add was refused because of the description, or null.</summary>
    public string? DescriptionMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        Jobs = await jobs.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        var result = await addJob.AddAsync(houseId, Title, Description, cancellationToken).ConfigureAwait(false);
        if (result.Problems.Count == 0)
        {
            return RedirectToPage();
        }

        TitleMessage = JobMessages.ForTitle(result.Problems);
        DescriptionMessage = JobMessages.ForDescription(result.Problems);
        Jobs = await jobs.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        return Page();
    }

    /// <summary>Deletes the member's house's job whose ID the row's form posted.</summary>
    public async Task<IActionResult> OnPostDeleteAsync([FromForm] string? job, CancellationToken cancellationToken)
    {
        if (!JobId.TryParse(job, out var jobId))
        {
            return NotFound();
        }

        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        var deleted = await jobs.DeleteAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        return deleted ? RedirectToPage() : NotFound();
    }

    /// <summary>The signed-in member's house. The membership gate has already refused anyone who isn't a member, so there is always one.</summary>
    private async Task<HouseId> HouseOfMemberAsync(CancellationToken cancellationToken) =>
        (await membership.FindMemberAsync(AccessAuthentication.EmailOf(User)!, cancellationToken).ConfigureAwait(false))!.HouseId;
}
