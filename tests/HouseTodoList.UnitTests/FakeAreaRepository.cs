using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

/// <summary>
/// An area repository that keeps what it is given in memory. Adding is refused for the names a test says are taken. A rename
/// ignores <see cref="TakenNames"/> and is refused when another area of the house has the name.
/// </summary>
internal sealed class FakeAreaRepository : IAreaRepository
{
    private readonly List<Area> added = [];

    /// <summary>The areas added and not deleted since, of every house, in the order they were added.</summary>
    internal IReadOnlyList<Area> Added => added;

    /// <summary>Names for which adding reports that the house already has them.</summary>
    internal HashSet<string> TakenNames { get; } = [];

    public Task<bool> AddAsync(Area area, CancellationToken cancellationToken = default)
    {
        if (TakenNames.Contains(area.Name))
        {
            return Task.FromResult(false);
        }

        added.Add(area);
        return Task.FromResult(true);
    }

    /// <summary>An area to lose once it has been listed, as if it went between a lookup and a save.</summary>
    internal AreaId? RemoveWhenListed { get; set; }

    public Task<AreaRenameOutcome> RenameAsync(HouseId houseId, AreaId areaId, string name, CancellationToken cancellationToken = default)
    {
        var index = added.FindIndex(a => a.HouseId == houseId && a.Id == areaId);
        if (index < 0)
        {
            return Task.FromResult(AreaRenameOutcome.NotFound);
        }

        if (added.Any(a => a.HouseId == houseId && a.Id != areaId && LowerAToZ(a.Name) == LowerAToZ(name)))
        {
            return Task.FromResult(AreaRenameOutcome.NameTaken);
        }

        added[index] = added[index] with { Name = name };
        return Task.FromResult(AreaRenameOutcome.Renamed);
    }

    public Task<bool> DeleteAsync(HouseId houseId, AreaId areaId, CancellationToken cancellationToken = default) =>
        Task.FromResult(added.RemoveAll(a => a.HouseId == houseId && a.Id == areaId) > 0);

    public Task<IReadOnlyList<Area>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Area> listed = [.. added.Where(a => a.HouseId == houseId).OrderBy(a => LowerAToZ(a.Name), StringComparer.Ordinal)];
        added.RemoveAll(a => a.Id == RemoveWhenListed);
        return Task.FromResult(listed);
    }

    private static string LowerAToZ(string name) =>
        string.Concat(name.Select(c => char.IsAsciiLetterUpper(c) ? char.ToLowerInvariant(c) : c));
}
