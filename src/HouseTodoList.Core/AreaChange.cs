namespace HouseTodoList.Core;

/// <summary>What an update does to a job's area: keep it (the default), or replace it.</summary>
public readonly record struct AreaChange
{
    private AreaChange(AreaId? areaId)
    {
        Replaces = true;
        AreaId = areaId;
    }

    /// <summary>False when the job keeps its area.</summary>
    public bool Replaces { get; }

    /// <summary>The area to store when <see cref="Replaces"/> is true; null clears it, meaning the whole house.</summary>
    public AreaId? AreaId { get; }

    /// <summary>Sets the job's area, or clears it when <paramref name="areaId"/> is null.</summary>
    public static AreaChange To(AreaId? areaId) => new(areaId);
}
