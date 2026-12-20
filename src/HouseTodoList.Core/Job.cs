namespace HouseTodoList.Core;

/// <summary>A job in one house's list.</summary>
public sealed record Job(JobId Id, HouseId HouseId, string Title, DateTimeOffset Created)
{
    /// <summary>The longest a job's title may be.</summary>
    public const int TitleMaxLength = 200;
}
