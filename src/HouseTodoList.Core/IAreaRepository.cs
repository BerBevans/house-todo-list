namespace HouseTodoList.Core;

/// <summary>
/// Reads and writes a house's areas. Every query is scoped to one house (ADR 0005).
/// Names are compared by one rule, both for uniqueness and for order: A to Z count as a to z,
/// and every other character is compared as it is.
/// </summary>
public interface IAreaRepository
{
    /// <summary>
    /// Stores an area. False only when the area's house already has its name, by the rule above;
    /// any other storage failure throws.
    /// </summary>
    Task<bool> AddAsync(Area area, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a new name for one of the house's areas. The name is taken only when another area of the house has it,
    /// by the rule above, so an area may change the case of its own. Any other storage failure throws.
    /// </summary>
    Task<AreaRenameOutcome> RenameAsync(HouseId houseId, AreaId areaId, string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes one of the house's areas, leaving its jobs with no area. False when the house has no such area.
    /// </summary>
    Task<bool> DeleteAsync(HouseId houseId, AreaId areaId, CancellationToken cancellationToken = default);

    /// <summary>Lists the house's areas, ordered by name by the rule above.</summary>
    Task<IReadOnlyList<Area>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default);
}

/// <summary>What came of asking the repository to rename an area.</summary>
public enum AreaRenameOutcome
{
    /// <summary>The new name was stored.</summary>
    Renamed,

    /// <summary>The house has no such area.</summary>
    NotFound,

    /// <summary>Another area of the house has the name.</summary>
    NameTaken,
}
