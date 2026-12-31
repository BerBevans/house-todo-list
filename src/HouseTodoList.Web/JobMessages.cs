using HouseTodoList.Core;

namespace HouseTodoList.Web;

/// <summary>What a page says about a job: its priority, and why its title, description, priority or area is refused.</summary>
internal static class JobMessages
{
    private const string EmptyTitle = "Enter a title.";
    private const string LongTitle = "The title must be 200 characters or fewer.";
    private const string LongDescription = "The description must be 2,000 characters or fewer.";
    private const string InvalidPriority = "Choose High, Medium or Low.";
    private const string InvalidArea = "Choose an area from the list.";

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

    /// <summary>The message about the posted priority, or null when none of the problems is about it.</summary>
    internal static string? ForInvalidPriority(IReadOnlyList<JobProblem> problems) =>
        problems.Contains(JobProblem.PriorityInvalid) ? InvalidPriority : null;

    /// <summary>The message about the posted area, or null when none of the problems is about it.</summary>
    internal static string? ForInvalidArea(IReadOnlyList<JobProblem> problems) =>
        problems.Contains(JobProblem.AreaInvalid) ? InvalidArea : null;

    /// <summary>The words for a job's priority.</summary>
    internal static string ForPriority(JobPriority priority) => priority switch
    {
        JobPriority.High => "High priority",
        JobPriority.Low => "Low priority",
        _ => "Medium priority",
    };
}
