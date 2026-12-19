namespace HouseTodoList.Core;

/// <summary>The identity of a member. It wraps a <see cref="Guid"/> so a member ID can't be passed where another kind is expected.</summary>
/// <param name="Value">The wrapped GUID.</param>
public readonly record struct MemberId(Guid Value)
{
    /// <summary>Makes the ID of a new member.</summary>
    public static MemberId New() => new(Guid.NewGuid());
}
