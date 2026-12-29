namespace HouseTodoList.Core;

/// <summary>Why an area couldn't be added.</summary>
public enum AreaProblem
{
    /// <summary>The name is empty once trimmed.</summary>
    NameEmpty,

    /// <summary>The trimmed name is longer than <see cref="Area.NameMaxLength"/>.</summary>
    NameTooLong,

    /// <summary>The house already has an area of this name.</summary>
    NameTaken,
}
