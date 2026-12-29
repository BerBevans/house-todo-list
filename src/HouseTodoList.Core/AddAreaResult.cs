namespace HouseTodoList.Core;

/// <summary>The outcome of adding an area: the area that was added, or the problem that stopped it.</summary>
/// <param name="Problem">Null when the area was added.</param>
/// <param name="Area">The added area, or null when there was a problem.</param>
public sealed record AddAreaResult(AreaProblem? Problem, Area? Area);
