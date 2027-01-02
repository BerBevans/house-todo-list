using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>The areas of the member's house, with a form that adds one and a button on each that deletes it.</summary>
internal sealed class AreasModel(HouseMembership membership, IAreaRepository areas, AddArea addArea) : PageModel
{
    /// <summary>What the member typed in "Name", kept as typed when the add is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Name { get; set; }

    /// <summary>The member's house's areas, in the order the repository gives them.</summary>
    public IReadOnlyList<Area> Areas { get; private set; } = [];

    /// <summary>Why the last add was refused, or null.</summary>
    public string? NameMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        Areas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var result = await addArea.AddAsync(houseId, Name, cancellationToken).ConfigureAwait(false);
        if (result.Problem is not { } problem)
        {
            return RedirectToPage();
        }

        // A post with no "Name" field at all shows an empty one.
        Name ??= "";
        NameMessage = AreaMessages.ForName(problem);
        Areas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        return Page();
    }

    /// <summary>Deletes the member's house's area whose ID the item's form posted.</summary>
    public async Task<IActionResult> OnPostDeleteAsync([FromForm] string? area, CancellationToken cancellationToken)
    {
        if (!AreaId.TryParse(area, out var areaId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var deleted = await areas.DeleteAsync(houseId, areaId, cancellationToken).ConfigureAwait(false);
        return deleted ? RedirectToPage() : NotFound();
    }
}
