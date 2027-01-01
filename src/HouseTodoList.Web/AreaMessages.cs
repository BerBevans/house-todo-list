using HouseTodoList.Core;

namespace HouseTodoList.Web;

/// <summary>What a page says about why an area's name is refused.</summary>
internal static class AreaMessages
{
    /// <summary>The message about the name.</summary>
    internal static string ForName(AreaProblem problem) => problem switch
    {
        AreaProblem.NameEmpty => "Enter a name.",
        AreaProblem.NameTooLong => "The name must be 100 characters or fewer.",
        AreaProblem.NameTaken => "There is already an area with that name.",
        AreaProblem.NameKeptForNoArea => $"{Area.WholeHouseName} is kept for jobs with no area. Choose another name.",
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null),
    };
}
