using System.Text.RegularExpressions;

namespace HouseTodoList.UnitTests;

/// <summary>Reads the lists of jobs on the home page's markup.</summary>
internal static class JobLists
{
    /// <summary>The markup inside the section with this ID, or nothing when the page has no such section.</summary>
    internal static string ListWithId(string page, string id) =>
        Regex.Match(page, $"<section id=\"{id}\">(.*?)</section>", RegexOptions.Singleline).Groups[1].Value;

    /// <summary>The job titles in the section with this ID, from the top, across its groups, as written in the markup.</summary>
    internal static IEnumerable<string> TitlesIn(string page, string id) => Titles(ListWithId(page, id));

    /// <summary>The group headings in the section with this ID, from the top, each one directly followed by its list.</summary>
    internal static IEnumerable<string> HeadingsIn(string page, string id) =>
        Regex.Matches(ListWithId(page, id), "<h3 class=\"area-name\">([^<]*)</h3>\\s*<ul class=\"jobs\">").Select(heading => heading.Groups[1].Value);

    /// <summary>The job titles in one group of the section with this ID, from the top, or none when it has no such group.</summary>
    internal static IEnumerable<string> TitlesUnder(string page, string id, string heading) =>
        Titles(Regex.Match(ListWithId(page, id), $"<h3 class=\"area-name\">{Regex.Escape(heading)}</h3>\\s*<ul class=\"jobs\">(.*?)</ul>", RegexOptions.Singleline).Groups[1].Value);

    private static IEnumerable<string> Titles(string markup) =>
        Regex.Matches(markup, "<div class=\"job-title\">(.*?)</div>").Select(title => title.Groups[1].Value);
}
