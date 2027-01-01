using System.ComponentModel.DataAnnotations;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>The page that renames an area. The area is named by the route's <c>id</c>, and one the member's house doesn't have answers 404.</summary>
internal sealed class RenameAreaModel(HouseMembership membership, IAreaRepository areas, RenameArea renameArea) : PageModel
{
    /// <summary>The "Name" field: the area's name, or what the member typed when the rename is refused.</summary>
    [BindProperty]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string? Name { get; set; }

    /// <summary>Why the last rename was refused, or null.</summary>
    public string? NameMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!TryReadAreaId(out var areaId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var houseAreas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        var area = houseAreas.SingleOrDefault(a => a.Id == areaId);
        if (area is null)
        {
            return NotFound();
        }

        Name = area.Name;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!TryReadAreaId(out var areaId))
        {
            return NotFound();
        }

        var houseId = await membership.HouseOfMemberAsync(User, cancellationToken).ConfigureAwait(false);
        var result = await renameArea.RenameAsync(houseId, areaId, Name, cancellationToken).ConfigureAwait(false);
        if (!result.Found)
        {
            return NotFound();
        }

        if (result.Problem is not { } problem)
        {
            return RedirectToPage("/Areas");
        }

        // A post with no "Name" field at all shows an empty one.
        Name ??= "";
        NameMessage = AreaMessages.ForName(problem);
        return Page();
    }

    private bool TryReadAreaId(out AreaId areaId) => AreaId.TryParse(RouteData.Values["id"] as string, out areaId);
}
