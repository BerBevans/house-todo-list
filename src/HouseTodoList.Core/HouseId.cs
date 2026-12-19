namespace HouseTodoList.Core;

/// <summary>The identity of a house. It wraps a <see cref="Guid"/> so a house ID can't be passed where another kind is expected.</summary>
/// <param name="Value">The wrapped GUID.</param>
public readonly record struct HouseId(Guid Value)
{
    /// <summary>Makes the ID of a new house.</summary>
    public static HouseId New() => new(Guid.NewGuid());
}
