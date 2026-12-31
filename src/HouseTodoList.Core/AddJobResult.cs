namespace HouseTodoList.Core;

/// <summary>The outcome of adding a job: the job that was added, or every problem that stopped it.</summary>
/// <param name="Problems">Empty when the job was added; otherwise at most one title problem, one description problem, one priority problem and one area problem.</param>
/// <param name="Job">The added job, or null when there was a problem.</param>
public sealed record AddJobResult(IReadOnlyList<JobProblem> Problems, Job? Job);
