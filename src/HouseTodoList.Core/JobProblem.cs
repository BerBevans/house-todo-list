namespace HouseTodoList.Core;

/// <summary>What was wrong with a job's title, description, priority or area.</summary>
public enum JobProblem
{
    /// <summary>The title is empty once trimmed.</summary>
    TitleEmpty,

    /// <summary>The trimmed title is longer than <see cref="Job.TitleMaxLength"/>.</summary>
    TitleTooLong,

    /// <summary>The trimmed description is longer than <see cref="Job.DescriptionMaxLength"/>.</summary>
    DescriptionTooLong,

    /// <summary>The posted priority is not exactly the name of a <see cref="JobPriority"/>.</summary>
    PriorityInvalid,

    /// <summary>The posted area is neither empty nor exactly the ID of one of the house's areas.</summary>
    AreaInvalid,
}
