using HouseTodoList.Core;

namespace HouseTodoList.Web;

/// <summary>What a page says about a job's title and description when they are refused.</summary>
internal static class JobMessages
{
    private const string EmptyTitle = "Enter a title.";
    private const string LongTitle = "The title must be 200 characters or fewer.";
    private const string LongDescription = "The description must be 2,000 characters or fewer.";

    /// <summary>The message about the title, or null when none of the problems is about it.</summary>
    internal static string? ForTitle(IReadOnlyList<JobProblem> problems)
    {
        if (problems.Contains(JobProblem.TitleEmpty))
        {
            return EmptyTitle;
        }

        return problems.Contains(JobProblem.TitleTooLong) ? LongTitle : null;
    }

    /// <summary>The message about the description, or null when none of the problems is about it.</summary>
    internal static string? ForDescription(IReadOnlyList<JobProblem> problems) =>
        problems.Contains(JobProblem.DescriptionTooLong) ? LongDescription : null;
}
