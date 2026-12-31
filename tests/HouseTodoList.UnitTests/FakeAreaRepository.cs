using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

/// <summary>An area repository that keeps what it is given in memory, and refuses the names a test says are taken.</summary>
internal sealed class FakeAreaRepository : IAreaRepository
{
    private readonly List<Area> added = [];

    /// <summary>The areas added, of every house, in the order they were added.</summary>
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

    public Task<IReadOnlyList<Area>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Area>>([.. added.Where(a => a.HouseId == houseId).OrderBy(a => LowerAToZ(a.Name), StringComparer.Ordinal)]);

    private static string LowerAToZ(string name) =>
        string.Concat(name.Select(c => char.IsAsciiLetterUpper(c) ? char.ToLowerInvariant(c) : c));
}
