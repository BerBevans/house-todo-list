namespace HouseTodoList.Core;

/// <summary>What was wrong with a job's title or description.</summary>
public enum JobProblem
{
    /// <summary>The title is empty once trimmed.</summary>
    TitleEmpty,

    /// <summary>The trimmed title is longer than <see cref="Job.TitleMaxLength"/>.</summary>
    TitleTooLong,

    /// <summary>The trimmed description is longer than <see cref="Job.DescriptionMaxLength"/>.</summary>
    DescriptionTooLong,
}
