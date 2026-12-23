namespace HouseTodoList.Core;

/// <summary>The identity of a job. It wraps a <see cref="Guid"/> so a job ID can't be passed where another kind is expected.</summary>
/// <param name="Value">The wrapped GUID.</param>
public readonly record struct JobId(Guid Value)
{
    /// <summary>Makes the ID of a new job.</summary>
    public static JobId New() => new(Guid.NewGuid());

    /// <summary>Reads a job ID from any text <see cref="Guid.TryParse(string?, out Guid)"/> accepts. When it fails, the ID is the default one.</summary>
    public static bool TryParse(string? text, out JobId id)
    {
        var parsed = Guid.TryParse(text, out var value);
        id = new JobId(value);
        return parsed;
    }
}
