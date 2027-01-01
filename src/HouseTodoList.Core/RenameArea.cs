namespace HouseTodoList.Core;

/// <summary>Renames one of a house's areas. The area keeps its ID, so its jobs stay in it.</summary>
public sealed class RenameArea(IAreaRepository areas)
{
    /// <summary>
    /// Looks the area up first, so an area the house doesn't have is not found, whatever was typed. Then checks the
    /// name with <see cref="AreaName.Check"/> and, when there is no problem, asks the repository to store it. A name
    /// another area of the house already has is <see cref="AreaProblem.NameTaken"/>. An area gone in the meantime is
    /// not found.
    /// </summary>
    public async Task<RenameAreaResult> RenameAsync(HouseId houseId, AreaId areaId, string? name, CancellationToken cancellationToken = default)
    {
        var houseAreas = await areas.ListAsync(houseId, cancellationToken).ConfigureAwait(false);
        var area = houseAreas.SingleOrDefault(a => a.Id == areaId);
        if (area is null)
        {
            return new RenameAreaResult(false);
        }

        var check = AreaName.Check(name);
        if (check.Problem is not null)
        {
            return new RenameAreaResult(true, check.Problem);
        }

        return await areas.RenameAsync(houseId, areaId, check.Name, cancellationToken).ConfigureAwait(false) switch
        {
            AreaRenameOutcome.Renamed => new RenameAreaResult(true, Area: area with { Name = check.Name }),
            AreaRenameOutcome.NameTaken => new RenameAreaResult(true, AreaProblem.NameTaken),
            _ => new RenameAreaResult(false),
        };
    }
}

/// <summary>The outcome of renaming an area. It was renamed when it was found and there is no problem.</summary>
/// <param name="Found">False when the house has no such area.</param>
/// <param name="Problem">Why the name was refused, or null.</param>
/// <param name="Area">The renamed area, or null when it was not renamed.</param>
public sealed record RenameAreaResult(bool Found, AreaProblem? Problem = null, Area? Area = null);
