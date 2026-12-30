namespace HouseTodoList.Core;

/// <summary>Adds an area to a house from the name a member typed.</summary>
public sealed class AddArea(IAreaRepository areas)
{
    /// <summary>
    /// Checks the name with <see cref="AreaName.Check"/> and, when there is no problem, asks the repository
    /// to store a new area of the house. A name the house already has is <see cref="AreaProblem.NameTaken"/>.
    /// </summary>
    public async Task<AddAreaResult> AddAsync(HouseId houseId, string? name, CancellationToken cancellationToken = default)
    {
        var check = AreaName.Check(name);
        if (check.Problem is not null)
        {
            return new AddAreaResult(check.Problem, null);
        }

        var area = new Area(AreaId.New(), houseId, check.Name);
        return await areas.AddAsync(area, cancellationToken).ConfigureAwait(false)
            ? new AddAreaResult(null, area)
            : new AddAreaResult(AreaProblem.NameTaken, null);
    }
}
