using System.Text.RegularExpressions;

namespace HouseTodoList.UnitTests;

/// <summary>Reads the lists of jobs on the home page's markup.</summary>
internal static class JobLists
{
    /// <summary>The markup inside the list with this ID, or nothing when the page has no such list.</summary>
    internal static string ListWithId(string page, string id) =>
        Regex.Match(page, $"<ul class=\"jobs\" id=\"{id}\">(.*?)</ul>", RegexOptions.Singleline).Groups[1].Value;

    /// <summary>The job titles in the list with this ID, from the top, as written in the markup.</summary>
    internal static IEnumerable<string> TitlesIn(string page, string id) =>
        Regex.Matches(ListWithId(page, id), "<div class=\"job-title\">(.*?)</div>").Select(title => title.Groups[1].Value);
}
