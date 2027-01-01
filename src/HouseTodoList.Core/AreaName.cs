namespace HouseTodoList.Core;

/// <summary>The rules for an area's name, and the tidying of the text they apply to.</summary>
public static class AreaName
{
    /// <summary>
    /// Trims the name, checks its length and then that it isn't <see cref="Area.WholeHouseName"/>, ignoring case.
    /// A missing name counts as empty. Characters are counted as a string's length.
    /// </summary>
    public static AreaNameCheck Check(string? name)
    {
        var trimmed = (name ?? "").Trim();
        AreaProblem? problem = trimmed.Length switch
        {
            0 => AreaProblem.NameEmpty,
            > Area.NameMaxLength => AreaProblem.NameTooLong,
            _ when trimmed.Equals(Area.WholeHouseName, StringComparison.OrdinalIgnoreCase) => AreaProblem.NameKeptForNoArea,
            _ => null,
        };

        return new AreaNameCheck(problem, trimmed);
    }
}

/// <summary>The outcome of checking an area's name. The name is fit to store only when there is no problem.</summary>
/// <param name="Problem">The rule the name breaks, or null.</param>
/// <param name="Name">The trimmed name.</param>
public sealed record AreaNameCheck(AreaProblem? Problem, string Name);
