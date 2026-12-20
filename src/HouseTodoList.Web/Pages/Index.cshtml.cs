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
    internal const string LongDescriptionMessage = "The description must be 2,000 characters or fewer.";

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

        if (result.Problems.Contains(AddJobProblem.TitleEmpty))
        {
            TitleMessage = EmptyTitleMessage;
        }
        else if (result.Problems.Contains(AddJobProblem.TitleTooLong))
        {
            TitleMessage = LongTitleMessage;
        }

        DescriptionMessage = result.Problems.Contains(AddJobProblem.DescriptionTooLong) ? LongDescriptionMessage : null;
        Jobs = await jobs.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        return Page();
    }

    /// <summary>The signed-in member's house. The membership gate has already refused anyone who isn't a member, so there is always one.</summary>
    private async Task<HouseId> HouseOfMemberAsync(CancellationToken cancellationToken) =>
        (await membership.FindMemberAsync(AccessAuthentication.EmailOf(User)!, cancellationToken).ConfigureAwait(false))!.HouseId;
}
