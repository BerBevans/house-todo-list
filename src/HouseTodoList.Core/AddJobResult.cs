namespace HouseTodoList.Core;

/// <summary>What was wrong with a new job's title or description.</summary>
public enum AddJobProblem
{
    /// <summary>The title is empty once trimmed.</summary>
    TitleEmpty,

    /// <summary>The trimmed title is longer than <see cref="Job.TitleMaxLength"/>.</summary>
    TitleTooLong,

    /// <summary>The trimmed description is longer than <see cref="Job.DescriptionMaxLength"/>.</summary>
    DescriptionTooLong,
}

/// <summary>The outcome of adding a job: the job that was added, or every problem that stopped it.</summary>
/// <param name="Problems">Empty when the job was added; otherwise at most one title problem and one description problem.</param>
/// <param name="Job">The added job, or null when there was a problem.</param>
public sealed record AddJobResult(IReadOnlyList<AddJobProblem> Problems, Job? Job);
