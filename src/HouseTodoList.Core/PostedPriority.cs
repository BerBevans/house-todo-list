namespace HouseTodoList.Core;

/// <summary>Reads the priority a member's form posted. Not the framework's enum parsing, which accepts numbers and other casings.</summary>
public static class PostedPriority
{
    /// <summary>
    /// Medium when nothing was posted (null), the priority when <paramref name="posted"/> is exactly its name,
    /// and otherwise null.
    /// </summary>
    public static JobPriority? Read(string? posted) => posted switch
    {
        null => JobPriority.Medium,
        nameof(JobPriority.High) => JobPriority.High,
        nameof(JobPriority.Medium) => JobPriority.Medium,
        nameof(JobPriority.Low) => JobPriority.Low,
        _ => null,
    };
}
