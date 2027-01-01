namespace HouseTodoList.Core;

/// <summary>Why an area couldn't be added or renamed.</summary>
public enum AreaProblem
{
    /// <summary>The name is empty once trimmed.</summary>
    NameEmpty,

    /// <summary>The trimmed name is longer than <see cref="Area.NameMaxLength"/>.</summary>
    NameTooLong,

    /// <summary>Another area of the house already has this name.</summary>
    NameTaken,

    /// <summary>The trimmed name is <see cref="Area.WholeHouseName"/> in any mix of upper and lower case.</summary>
    NameKeptForNoArea,
}
