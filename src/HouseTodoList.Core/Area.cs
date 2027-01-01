namespace HouseTodoList.Core;

/// <summary>An area of one house, such as a room or the garden.</summary>
public sealed record Area(AreaId Id, HouseId HouseId, string Name)
{
    /// <summary>The longest an area's name may be.</summary>
    public const int NameMaxLength = 100;

    /// <summary>What the pages call a job with no area, so no area may be given this name.</summary>
    public const string WholeHouseName = "Whole house";
}
