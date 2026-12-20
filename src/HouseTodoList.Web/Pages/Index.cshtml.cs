using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>The home page: the house's jobs, and a form that adds one.</summary>
internal sealed class IndexModel(HouseMembership membership, IJobRepository jobs, AddJob addJob) : PageModel
{
    internal const string EmptyTitleMessage = "Enter a title.";
    internal const string LongTitleMessage = "The title must be 200 characters or fewer.";

    /// <summary>What the member typed in "Title", kept as typed when the add is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Title { get; set; }

    /// <summary>The member's house's jobs, oldest first.</summary>
    public IReadOnlyList<Job> Jobs { get; private set; } = [];

    /// <summary>Why the last add was refused, or null.</summary>
    public string? TitleMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        Jobs = await jobs.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var houseId = await HouseOfMemberAsync(cancellationToken).ConfigureAwait(false);
        var result = await addJob.AddAsync(houseId, Title, cancellationToken).ConfigureAwait(false);
        if (result.Problem == AddJobProblem.None)
        {
            return RedirectToPage();
        }

        TitleMessage = result.Problem == AddJobProblem.TitleEmpty ? EmptyTitleMessage : LongTitleMessage;
        Jobs = await jobs.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        return Page();
    }

    /// <summary>The signed-in member's house. The membership gate has already refused anyone who isn't a member, so there is always one.</summary>
    private async Task<HouseId> HouseOfMemberAsync(CancellationToken cancellationToken) =>
        (await membership.FindMemberAsync(AccessAuthentication.EmailOf(User)!, cancellationToken).ConfigureAwait(false))!.HouseId;
}
