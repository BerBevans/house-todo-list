using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>The jobs of one area, or of the whole house, under the heading the home page gives them.</summary>
internal sealed record JobGroup(string Heading, IReadOnlyList<Job> Jobs);

/// <summary>The home page: a form that adds a job, the open jobs, each with buttons that mark it done or delete it, and the done jobs, each with a button that brings it back, under one button that deletes them all. Both are grouped by area.</summary>
internal sealed class IndexModel(HouseMembership membership, IJobRepository jobs, IAreaRepository areas, AddJob addJob) : PageModel
{
    /// <summary>What the member typed in "Title", kept as typed when the add is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Title { get; set; }

    /// <summary>What the member typed in "Description (optional)", kept as typed when the add is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Description { get; set; }

    /// <summary>What "Priority" posted: null when the form had no such field, and an empty value stays empty so that it is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Priority { get; set; }

    /// <summary>The priority the dropdown shows selected: the posted one when it is valid, otherwise Medium.</summary>
    public JobPriority SelectedPriority => PostedPriority.Read(Priority) ?? JobPriority.Medium;

    /// <summary>What "Area" posted: null when the form had no such field, and an empty value stays empty.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Area { get; set; }

    /// <summary>The member's house's areas, which the dropdown offers after "Whole house".</summary>
    public IReadOnlyList<Area> Areas { get; private set; } = [];

    /// <summary>The area the dropdown shows selected: the posted one when it is valid, otherwise null for "Whole house".</summary>
    public AreaId? SelectedArea => PostedArea.TryRead(Area, Areas, out var areaId) ? areaId : null;

    /// <summary>The member's house's jobs, in priority order and oldest first within a priority.</summary>
    public IReadOnlyList<Job> Jobs { get; private set; } = [];

    /// <summary>
    /// The open or the done ones of <see cref="Jobs"/> grouped by area: "Whole house" first, then <see cref="Areas"/> in their order,
    /// leaving out a group with no jobs. Jobs keep their order within a group, and one whose area isn't in <see cref="Areas"/> is in "Whole house".
    /// </summary>
    public IReadOnlyList<JobGroup> GroupsOfJobsThatAre(bool done)
    {
        var byArea = Jobs.Where(job => job.Done == done)
            .ToLookup(job => Areas.Any(area => area.Id == job.AreaId) ? job.AreaId : null);
        IEnumerable<JobGroup> groups =
        [
            new(Core.Area.WholeHouseName, [.. byArea[null]]),
            .. Areas.Select(area => new JobGroup(area.Name, [.. byArea[area.Id]])),
        ];
        return [.. groups.Where(group => group.Jobs.Count > 0)];
    }

    /// <summary>Why the last add was refused because of the title, or null.</summary>
    public string? TitleMessage { get; private set; }

    /// <summary>Why the last add was refused because of the description, or null.</summary>
    public string? DescriptionMessage { get; private set; }

    /// <summary>Why the last add was refused because of the priority, or null.</summary>
    public string? PriorityMessage { get; private set; }

    /// <summary>Why the last add was refused because of the area, or null.</summary>
    public string? AreaMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        await LoadAsync(houseId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var result = await addJob.AddAsync(houseId, Title, Description, Priority, Area, cancellationToken).ConfigureAwait(false);
        if (result.Problems.Count == 0)
        {
            return RedirectToPage();
        }

        TitleMessage = JobMessages.ForTitle(result.Problems);
        DescriptionMessage = JobMessages.ForDescription(result.Problems);
        PriorityMessage = JobMessages.ForInvalidPriority(result.Problems);
        AreaMessage = JobMessages.ForInvalidArea(result.Problems);
        await LoadAsync(houseId, cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private async Task LoadAsync(HouseId houseId, CancellationToken cancellationToken)
    {
        Jobs = await jobs.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        Areas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes the member's house's job whose ID the row's form posted.</summary>
    public async Task<IActionResult> OnPostDeleteAsync([FromForm] string? job, CancellationToken cancellationToken)
    {
        if (!JobId.TryParse(job, out var jobId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var deleted = await jobs.DeleteAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        return deleted ? RedirectToPage() : NotFound();
    }

    /// <summary>Marks done the member's house's job whose ID the row's form posted.</summary>
    public async Task<IActionResult> OnPostDoneAsync([FromForm] string? job, CancellationToken cancellationToken)
    {
        if (!JobId.TryParse(job, out var jobId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var marked = await jobs.MarkDoneAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        return marked ? RedirectToPage() : NotFound();
    }

    /// <summary>Makes open again the member's house's job whose ID the row's form posted.</summary>
    public async Task<IActionResult> OnPostUndoAsync([FromForm] string? job, CancellationToken cancellationToken)
    {
        if (!JobId.TryParse(job, out var jobId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var reopened = await jobs.ReopenAsync(houseId, jobId, cancellationToken).ConfigureAwait(false);
        return reopened ? RedirectToPage() : NotFound();
    }

    /// <summary>Deletes the done jobs of the member's house, however many there are.</summary>
    public async Task<IActionResult> OnPostClearDoneAsync(CancellationToken cancellationToken)
    {
        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        await jobs.ClearDoneAsync(houseId, cancellationToken).ConfigureAwait(false);
        return RedirectToPage();
    }
}
