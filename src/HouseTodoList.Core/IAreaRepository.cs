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

    /// <summary>Lists the house's areas, ordered by name by the rule above.</summary>
    Task<IReadOnlyList<Area>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default);
}
