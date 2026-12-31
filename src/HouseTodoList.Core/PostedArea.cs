namespace HouseTodoList.Core;

/// <summary>
/// Reads the area a member's form posted. It compares text with the IDs of the areas offered and parses nothing,
/// because parsing accepts other spellings of the same ID.
/// </summary>
public static class PostedArea
{
    /// <summary>
    /// False unless <paramref name="posted"/> is null or empty, which mean the whole house (a null
    /// <paramref name="areaId"/>), or is exactly the ID of one of <paramref name="areas"/>, which must be the house's own.
    /// </summary>
    public static bool TryRead(string? posted, IReadOnlyList<Area> areas, out AreaId? areaId)
    {
        areaId = areas.FirstOrDefault(area => string.Equals(area.Id.Value.ToString(), posted, StringComparison.Ordinal))?.Id;
        return areaId is not null || string.IsNullOrEmpty(posted);
    }
}
