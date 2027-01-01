namespace HouseTodoList.Core;

/// <summary>The identity of an area. It wraps a <see cref="Guid"/> so an area ID can't be passed where another kind is expected.</summary>
/// <param name="Value">The wrapped GUID.</param>
public readonly record struct AreaId(Guid Value)
{
    /// <summary>Makes the ID of a new area.</summary>
    public static AreaId New() => new(Guid.NewGuid());

    /// <summary>Reads an area ID from any text <see cref="Guid.TryParse(string?, out Guid)"/> accepts. When it fails, the ID is the default one.</summary>
    public static bool TryParse(string? text, out AreaId id)
    {
        var parsed = Guid.TryParse(text, out var value);
        id = new AreaId(value);
        return parsed;
    }
}
