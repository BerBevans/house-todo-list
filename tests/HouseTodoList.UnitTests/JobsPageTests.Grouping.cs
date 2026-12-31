using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using static HouseTodoList.UnitTests.JobLists;

namespace HouseTodoList.UnitTests;

public sealed partial class JobsPageTests
{
    private const string OpenHeadingThenSection = "<h2 id=\"open-heading\">Open jobs</h2>\\s*<section id=\"open-jobs\">";

    [Fact]
    public async Task OpenJobsAreGroupedUnderWholeHouseThenEachAreaByName()
    {
        await AddGroupingExample();

        var page = await Load();

        AssertGroupingExample(page);
    }

    [Fact]
    public async Task ARefusedAddShowsTheSameGroupsBelowTheForm()
    {
        await AddGroupingExample();

        using var response = await Submit("");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("Add job", StringComparison.Ordinal) < page.IndexOf("id=\"open-jobs\"", StringComparison.Ordinal));
        AssertGroupingExample(page);
    }

    [Fact]
    public async Task AnAreaOrTheWholeHouseWithNoJobsHasNoHeading()
    {
        await AddArea("Garden");
        var shed = await AddArea("Shed");
        await AddGrouped("Oil hinges", shed);

        var page = await Load();

        Assert.Equal(["Shed"], HeadingsIn(page, "open-jobs"));
    }

    [Fact]
    public async Task AHouseWithNoAreasShowsItsJobsUnderWholeHouse()
    {
        await AddGrouped("Change fuse");

        var page = await Load();

        Assert.Equal(["Whole house"], HeadingsIn(page, "open-jobs"));
        Assert.Equal(["Change fuse"], TitlesUnder(page, "open-jobs", "Whole house"));
    }

    [Fact]
    public async Task AJobWhoseAreaWasNotLoadedJoinsTheOneWholeHouseGroupInTheExistingOrder()
    {
        var gone = AreaId.New().Value.ToString();
        await AddGrouped("First", priority: JobPriority.High);
        await AddGrouped("Second", gone, JobPriority.Medium);
        await AddGrouped("Third", priority: JobPriority.Low);
        await AddGrouped("Old job", gone, done: true);

        var page = await Load();

        Assert.Equal(["Whole house"], HeadingsIn(page, "open-jobs"));
        Assert.Equal(["First", "Second", "Third"], TitlesUnder(page, "open-jobs", "Whole house"));
        Assert.Equal(["Whole house"], HeadingsIn(page, "done-jobs"));
        Assert.Equal(["Old job"], TitlesUnder(page, "done-jobs", "Whole house"));
    }

    [Fact]
    public async Task AnAreaNamedWholeHouseKeepsItsOwnGroupAfterTheJobsWithNoArea()
    {
        var sameName = await AddArea("Whole house");
        await AddGrouped("In the area", sameName, JobPriority.High);
        await AddGrouped("No area", priority: JobPriority.Low);

        var page = await Load();

        Assert.Equal(["Whole house", "Whole house"], HeadingsIn(page, "open-jobs"));
        Assert.Equal(["No area", "In the area"], TitlesIn(page, "open-jobs"));
    }

    [Fact]
    public async Task JobsInsideAGroupKeepPriorityThenAgeOrderAndGroupsDoNotFollowPriority()
    {
        var bathroom = await AddArea("Bathroom");
        var second = await AddArea("bathroom-2");
        await AddGrouped("Sweep yard", priority: JobPriority.Low);
        await AddGrouped("Fix tap", bathroom, JobPriority.Medium);
        await AddGrouped("Fit bath", bathroom, JobPriority.High);
        await AddGrouped("Tile floor", bathroom, JobPriority.Medium);
        await AddGrouped("Remodel the bathroom", second, JobPriority.High);

        var page = await Load();

        Assert.Equal(["Sweep yard"], TitlesUnder(page, "open-jobs", "Whole house"));
        Assert.Equal(["Fit bath", "Fix tap", "Tile floor"], TitlesUnder(page, "open-jobs", "Bathroom"));
        Assert.Equal(["Remodel the bathroom"], TitlesUnder(page, "open-jobs", "bathroom-2"));
        Assert.Equal(["Sweep yard", "Fit bath", "Fix tap", "Tile floor", "Remodel the bathroom"], TitlesIn(page, "open-jobs"));
    }

    [Fact]
    public async Task DoneJobsAreGroupedTheSameWayUnderOneClearButton()
    {
        await AddDoneExample();

        var page = await Load();

        Assert.Matches("<h2 id=\"done-heading\">Done jobs</h2>\\s*<form[^>]*handler=ClearDone\">\\s*<button[^>]*>Clear done jobs</button>\\s*<input[^>]*>\\s*</form>\\s*<section id=\"done-jobs\">", page);
        Assert.Single(Regex.Matches(page, "Clear done jobs"));
        Assert.Equal(["Whole house", "Garden"], HeadingsIn(page, "done-jobs"));
        Assert.Equal(["Old tap"], TitlesUnder(page, "done-jobs", "Whole house"));
        Assert.Equal(["Old fence", "Old bulbs"], TitlesUnder(page, "done-jobs", "Garden"));
    }

    [Fact]
    public async Task AnAreaHasAHeadingOnlyInTheListThatHasItsJobs()
    {
        await AddDoneExample();

        var page = await Load();

        Assert.Equal(["Shed"], HeadingsIn(page, "open-jobs"));
        Assert.DoesNotContain("Shed", HeadingsIn(page, "done-jobs"));
    }

    [Fact]
    public async Task ClearingDeletesTheDoneJobsOfEveryGroup()
    {
        await AddDoneExample();

        using var response = await app.PressAsync("Clear done jobs");
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("Oil hinges", Assert.Single(await jobs.ListAsync(houseId)).Title);
        Assert.DoesNotContain("done-jobs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Done jobs", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobsButtonsActOnItAndItStaysInItsAreasGroup()
    {
        var garden = await AddArea("Garden");
        await AddGrouped("Mend fence", garden);
        await AddGrouped("Change fuse");
        await AddGrouped("Old tap", garden, done: true);

        var before = await Load();
        using var marked = await app.PressAsync("Mark done Mend fence");
        var done = await Load();
        using var undone = await app.PressAsync("Undo Mend fence");
        var reopened = await Load();

        Assert.Equal(["Mend fence"], TitlesUnder(before, "open-jobs", "Garden"));
        Assert.Equal(["Change fuse"], TitlesUnder(before, "open-jobs", "Whole house"));
        Assert.Equal(["Old tap"], TitlesUnder(before, "done-jobs", "Garden"));
        foreach (var title in new[] { "Mend fence", "Change fuse" })
        {
            var row = Row(before, "open-jobs", title);
            Assert.Contains($"aria-label=\"Edit {title}\">Edit</a>", row, StringComparison.Ordinal);
            Assert.Single(TestForms.FormsWithButton(row, $"Mark done {title}"));
            Assert.Single(TestForms.FormsWithButton(row, $"Delete {title}"));
        }

        Assert.Single(TestForms.FormsWithButton(Row(before, "done-jobs", "Old tap"), "Undo Old tap"));
        Assert.Equal(["Mend fence", "Old tap"], TitlesUnder(done, "done-jobs", "Garden"));
        Assert.DoesNotContain("Mend fence", TitlesIn(done, "open-jobs"));
        Assert.Equal(["Mend fence"], TitlesUnder(reopened, "open-jobs", "Garden"));
    }

    [Fact]
    public async Task AnotherHousesAreasAndJobsMakeNoGroup()
    {
        await AddArea("Garden");
        await AddGrouped("Change fuse");
        var theirs = new Area(AreaId.New(), HouseId.New(), "Attic");
        await areas.AddAsync(theirs);
        await jobs.AddAsync(new Job(JobId.New(), theirs.HouseId, "Neighbours job", AccessApp.Now, AreaId: theirs.Id));

        var page = await Load();

        Assert.Equal(["Whole house"], HeadingsIn(page, "open-jobs"));
        Assert.Equal(["Change fuse"], TitlesUnder(page, "open-jobs", "Whole house"));
        Assert.DoesNotContain("<h3 class=\"area-name\">Attic</h3>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupHeadingsAreLevelThreeAndOnlyJobsAreListItems()
    {
        var garden = await AddArea("Garden");
        await AddGrouped("Mend fence", garden);
        await AddGrouped("Change fuse");
        await AddGrouped("Old fence", garden, done: true);
        await AddGrouped("Old tap", done: true);

        var page = await Load();

        Assert.Equal(
            ["<h2 id=\"open-heading\">Open jobs</h2>", "<h2 id=\"done-heading\">Done jobs</h2>"],
            Regex.Matches(page, "<h2[^>]*>.*?</h2>").Select(heading => heading.Value));
        Assert.Matches(OpenHeadingThenSection, page);
        foreach (var id in new[] { "open-jobs", "done-jobs" })
        {
            var section = ListWithId(page, id);
            Assert.Equal(["<h3 class=\"area-name\">", "<h3 class=\"area-name\">"], Regex.Matches(section, "<h[1-6][^>]*>").Select(heading => heading.Value));
            var lists = Regex.Matches(section, "<ul[^>]*>(.*?)</ul>", RegexOptions.Singleline);
            Assert.Equal(2, lists.Count);
            Assert.All(lists, list => Assert.Equal("", Regex.Replace(list.Groups[1].Value, "<li>.*?</li>", "", RegexOptions.Singleline).Trim()));
            Assert.All(Regex.Matches(section, "<li>(.*?)</li>", RegexOptions.Singleline), row => Assert.DoesNotMatch("<(ul|ol|li)\\b", row.Groups[1].Value));
            Assert.Single(Regex.Matches(page, $"id=\"{id}\""));
            Assert.DoesNotMatch($"<ul[^>]*id=\"{id}\"", page);
        }

        Assert.Equal(4, Regex.Count(page, "<li>"));
    }

    [Fact]
    public async Task WithNoOpenJobsThereIsNoOpenHeadingOrSection()
    {
        await AddGrouped("Old tap", done: true);

        var page = await Load();

        Assert.Contains("<p id=\"no-open-jobs\">No open jobs.</p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("open-heading", page, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"open-jobs\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoJobsThereIsNoSectionOrLevelTwoHeading()
    {
        await AddArea("Garden");

        var page = await Load();

        Assert.Contains("No jobs yet.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<section", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<h3", page, StringComparison.Ordinal);
    }

    private static void AssertGroupingExample(string page)
    {
        Assert.Matches(OpenHeadingThenSection, page);
        Assert.Equal(["Whole house", "Bathroom", "garden", "Shed"], HeadingsIn(page, "open-jobs"));
        Assert.Equal(4, Regex.Count(page, "<h3"));
        Assert.Equal(["Change fuse"], TitlesUnder(page, "open-jobs", "Whole house"));
        Assert.Equal(["Fit bath"], TitlesUnder(page, "open-jobs", "Bathroom"));
        Assert.Equal(["Mend fence", "Buy bulbs"], TitlesUnder(page, "open-jobs", "garden"));
        Assert.Equal(["Paint door"], TitlesUnder(page, "open-jobs", "Shed"));
    }

    private async Task AddGroupingExample()
    {
        var shed = await AddArea("Shed").ConfigureAwait(false);
        var garden = await AddArea("garden").ConfigureAwait(false);
        var bathroom = await AddArea("Bathroom").ConfigureAwait(false);
        await AddGrouped("Mend fence", garden).ConfigureAwait(false);
        await AddGrouped("Fit bath", bathroom).ConfigureAwait(false);
        await AddGrouped("Paint door", shed).ConfigureAwait(false);
        await AddGrouped("Buy bulbs", garden).ConfigureAwait(false);
        await AddGrouped("Change fuse").ConfigureAwait(false);
    }

    private async Task AddDoneExample()
    {
        var garden = await AddArea("Garden").ConfigureAwait(false);
        var shed = await AddArea("Shed").ConfigureAwait(false);
        await AddGrouped("Oil hinges", shed).ConfigureAwait(false);
        await AddGrouped("Old fence", garden, done: true).ConfigureAwait(false);
        await AddGrouped("Old bulbs", garden, done: true).ConfigureAwait(false);
        await AddGrouped("Old tap", done: true).ConfigureAwait(false);
    }

    // Each job is a minute newer than the one added before it.
    private async Task AddGrouped(string title, string? area = null, JobPriority priority = JobPriority.Medium, bool done = false)
    {
        var created = AccessApp.Now.AddMinutes((await jobs.ListAsync(houseId).ConfigureAwait(false)).Count);
        AreaId? areaId = area is null ? null : new AreaId(Guid.Parse(area));
        await jobs.AddAsync(new Job(JobId.New(), houseId, title, created, Done: done, Priority: priority, AreaId: areaId)).ConfigureAwait(false);
    }
}
