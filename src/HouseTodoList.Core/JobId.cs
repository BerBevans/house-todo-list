namespace HouseTodoList.Core;

/// <summary>The identity of a job. It wraps a <see cref="Guid"/> so a job ID can't be passed where another kind is expected.</summary>
/// <param name="Value">The wrapped GUID.</param>
public readonly record struct JobId(Guid Value)
{
    /// <summary>Makes the ID of a new job.</summary>
    public static JobId New() => new(Guid.NewGuid());
}
