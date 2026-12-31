namespace HouseTodoList.Core;

/// <summary>A job in one house's list, open until it is done. The description is optional free text with <c>\n</c> line breaks, or null. A null area means the whole house.</summary>
public sealed record Job(JobId Id, HouseId HouseId, string Title, DateTimeOffset Created, string? Description = null, bool Done = false, JobPriority Priority = JobPriority.Medium, AreaId? AreaId = null)
{
    /// <summary>The longest a job's title may be.</summary>
    public const int TitleMaxLength = 200;

    /// <summary>The longest a job's description may be.</summary>
    public const int DescriptionMaxLength = 2000;
}
