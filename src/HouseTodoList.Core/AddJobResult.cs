namespace HouseTodoList.Core;

/// <summary>What was wrong with a new job's title, if anything.</summary>
public enum AddJobProblem
{
    /// <summary>Nothing: the job was added.</summary>
    None,

    /// <summary>The title is empty once trimmed.</summary>
    TitleEmpty,

    /// <summary>The trimmed title is longer than <see cref="Job.TitleMaxLength"/>.</summary>
    TitleTooLong,
}

/// <summary>The outcome of adding a job: the job that was added, or the problem that stopped it.</summary>
/// <param name="Problem"><see cref="AddJobProblem.None"/> when the job was added.</param>
/// <param name="Job">The added job, or null when there was a problem.</param>
public sealed record AddJobResult(AddJobProblem Problem, Job? Job);
