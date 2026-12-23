namespace HouseTodoList.Core;

/// <summary>The rules for a job's title and description, and the tidying of the text they apply to.</summary>
public static class JobText
{
    /// <summary>
    /// Trims the title and the description and checks both. A missing title counts as empty and a missing or empty
    /// description means none. Line breaks in the description become <c>\n</c> before it is counted.
    /// Characters are counted as a string's length.
    /// Both fields are checked, so there can be a title problem and a description problem together.
    /// </summary>
    public static JobTextCheck Check(string? title, string? description)
    {
        var trimmedTitle = (title ?? "").Trim();
        var trimmedDescription = (description ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();

        var problems = new List<JobProblem>();
        if (trimmedTitle.Length == 0)
        {
            problems.Add(JobProblem.TitleEmpty);
        }
        else if (trimmedTitle.Length > Job.TitleMaxLength)
        {
            problems.Add(JobProblem.TitleTooLong);
        }

        if (trimmedDescription.Length > Job.DescriptionMaxLength)
        {
            problems.Add(JobProblem.DescriptionTooLong);
        }

        return new JobTextCheck(problems, trimmedTitle, trimmedDescription.Length == 0 ? null : trimmedDescription);
    }
}

/// <summary>The outcome of checking a job's title and description. The text is fit to store only when there are no problems.</summary>
/// <param name="Problems">At most one title problem, then at most one description problem.</param>
/// <param name="Title">The trimmed title.</param>
/// <param name="Description">The description with <c>\n</c> line breaks, trimmed, or null when empty.</param>
public sealed record JobTextCheck(IReadOnlyList<JobProblem> Problems, string Title, string? Description);
