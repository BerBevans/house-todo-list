using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using static HouseTodoList.UnitTests.JobsPageTests;

namespace HouseTodoList.UnitTests;

public sealed partial class EditJobPageTests
{
    private const string AreaMessage = "<p id=\"Area-error\" class=\"error\" role=\"alert\">Choose an area from the list.</p>";

    private readonly FakeAreaRepository areas = new();

    [Fact]
    public async Task TheEditFormHasAnAreaDropdownWithTheJobsOwnAreaSelected()
    {
        var shed = await AddArea("Shed");
        var garden = await AddArea("garden");
        var bathroom = await AddArea("Bathroom");
        await areas.AddAsync(new Area(AreaId.New(), HouseId.New(), "Attic"));
        var inShed = await AddInArea(shed);

        var page = await Load(PathOf(inShed.Id));
        var withoutArea = await Load(PathOf(tap.Id));

        Assert.Matches("""(?s)<select id="Priority".*?</select>\s*<label for="Area">Area</label>\s*<select id="Area" name="Area">.*?</select>\s*<button type="submit">Save changes</button>""", page);
        Assert.Equal(["=Whole house", $"{Value(bathroom)}=Bathroom", $"{Value(garden)}=garden", $"{Value(shed)}=Shed"], Options(page, "Area"));
        Assert.Equal(Value(shed), Selected(page, "Area"));
        Assert.Equal("", Selected(withoutArea, "Area"));
        Assert.DoesNotContain("id=\"Area-error\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEditPageOfAHouseWithNoAreasOffersOnlyTheWholeHouse()
    {
        var page = await Load(PathOf(tap.Id));

        Assert.Equal(["=Whole house"], Options(page, "Area"));
        Assert.Equal("", Selected(page, "Area"));
    }

    [Fact]
    public async Task AChosenAreaIsSavedWithTheTitleDescriptionAndPriority()
    {
        foreach (var area in new[] { await AddArea("Garden"), await AddArea("Shed") })
        {
            using var response = await SaveWithArea(tap.Id, Value(area), "Mend the tap", "New washer", "High");

            Assert.Equal(HttpStatusCode.Found, response.StatusCode);
            Assert.Equal("/", response.Headers.Location?.OriginalString);
            Assert.Equal(tap with { Title = "Mend the tap", Description = "New washer", Priority = JobPriority.High, AreaId = area }, await Stored());
        }
    }

    [Fact]
    public async Task ChoosingTheWholeHouseClearsTheJobsArea()
    {
        var job = await AddInArea(await AddArea("Garden"));

        using var response = await SaveWithArea(job.Id, "", "Fix gutter", "Back wall");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(job with { Title = "Fix gutter", Description = "Back wall", AreaId = null }, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task APostWithNoAreaFieldSavesTheTextAndKeepsTheArea()
    {
        var job = await AddInArea(await AddArea("Garden"));

        using var inGarden = await Save(job.Id, "Fix gutter", "Back wall");
        using var withoutArea = await Save(tap.Id, "Mend the tap", "New washer");

        Assert.All([inGarden, withoutArea], response => Assert.Equal(HttpStatusCode.Found, response.StatusCode));
        Assert.Equal(job with { Title = "Fix gutter", Description = "Back wall" }, await jobs.FindAsync(houseId, job.Id));
        Assert.Equal(tap with { Title = "Mend the tap", Description = "New washer" }, await Stored());
    }

    [Fact]
    public async Task AnEditWithAnAreaThatIsNotExactlyOneOfTheOptionsSavesNothing()
    {
        var garden = new AreaId(Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"));
        await areas.AddAsync(new Area(garden, houseId, "Garden"));
        var others = new Area(AreaId.New(), HouseId.New(), "Attic");
        await areas.AddAsync(others);
        var job = await AddInArea(garden);
        var own = Value(garden);
        string[] refused =
        [
            Value(others.Id), Guid.NewGuid().ToString(), "garden", "1", " ",
            own.ToUpperInvariant(), garden.Value.ToString("B"), garden.Value.ToString("N"), own + " ",
        ];

        foreach (var posted in refused)
        {
            using var response = await SaveWithArea(job.Id, posted, "Fix gutter", "Back wall", "Low");

            Assert.Equal((posted, HttpStatusCode.OK), (posted, response.StatusCode));
            Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
        }
    }

    [Fact]
    public async Task ARefusedAreaOnAnEditIsExplainedSelectsTheJobsOwnAndKeepsTheRest()
    {
        var garden = await AddArea("Garden");
        await AddArea("Shed");
        var job = await AddInArea(garden, JobPriority.High);

        using var response = await SaveWithArea(job.Id, Guid.NewGuid().ToString(), "Fix gutter", "Back wall", "Low");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(AreaMessage, page, StringComparison.Ordinal);
        Assert.Contains("<select id=\"Area\" name=\"Area\" aria-describedby=\"Area-error\">", page, StringComparison.Ordinal);
        Assert.Equal(Value(garden), Selected(page, "Area"));
        Assert.Matches("<input id=\"Title\"[^>]*value=\"Fix gutter\"", page);
        Assert.Matches("<textarea id=\"Description\"[^>]*>Back wall</textarea>", page);
        Assert.Equal("Low", Selected(page, "Priority"));
        Assert.All(["Title", "Description", "Priority"], field => Assert.DoesNotContain($"aria-describedby=\"{field}-error\"", page, StringComparison.Ordinal));
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    [Theory]
    [InlineData(true, "Shed", "Shed")]
    [InlineData(true, "", "")]
    [InlineData(true, null, "Garden")]
    [InlineData(false, null, "")]
    public async Task ARefusedTitleKeepsAValidPostedAreaAndOtherwiseTheJobsOwn(bool inGarden, string? posted, string selected)
    {
        var garden = await AddArea("Garden");
        var shed = await AddArea("Shed");
        var job = inGarden ? await AddInArea(garden) : tap;
        string ValueNamed(string name) => name switch { "Garden" => Value(garden), "Shed" => Value(shed), _ => name };

        using var response = posted is null ? await Save(job.Id, "", "") : await SaveWithArea(job.Id, ValueNamed(posted), "");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Equal(ValueNamed(selected), Selected(page, "Area"));
        Assert.DoesNotContain("Area-error", page, StringComparison.Ordinal);
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task TitleDescriptionPriorityAndAreaProblemsOnAnEditAreAllShownTogether()
    {
        await AddArea("Garden");

        using var response = await SaveWithArea(tap.Id, "nonsense", "", new string('d', Job.DescriptionMaxLength + 1), "Urgent");
        var page = await response.Content.ReadAsStringAsync();

        Assert.All(["Enter a title.", "The description must be 2,000 characters or fewer.", PriorityMessage, AreaMessage], message => Assert.Contains(message, page, StringComparison.Ordinal));
        Assert.All(["Title", "Description", "Priority", "Area"], field => Assert.Matches($"id=\"{field}\"[^>]*aria-describedby=\"{field}-error\"", page));
        Assert.Equal(tap, await Stored());
    }

    [Theory]
    [InlineData("Mend the tap", "", false)]
    [InlineData("", "nonsense", false)]
    [InlineData("Mend the tap", "", true)]
    public async Task ADoneJobsAreaCannotBeChanged(string title, string posted, bool doneAfterTheFind)
    {
        var job = await AddInArea(await AddArea("Garden"));
        jobs.MarkDoneWhenFound = doneAfterTheFind;
        if (!doneAfterTheFind)
        {
            await jobs.MarkDoneAsync(houseId, job.Id);
        }

        using var response = await app.PostWithTokenFromAsync("/", PathOf(job.Id), [.. Fields(title, ""), new("Area", posted)]);

        await AssertRefusedSave(response);
        Assert.Equal(job with { Done = true }, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task AnEditChecksAndChangesTheAreaOnlyInsideTheMembersOwnHouse()
    {
        var own = await AddArea("Garden");
        var theirArea = new Area(AreaId.New(), HouseId.New(), "Garden");
        await areas.AddAsync(theirArea);
        var theirs = new Job(JobId.New(), theirArea.HouseId, "Neighbours job", AccessApp.Now, AreaId: theirArea.Id);
        await jobs.AddAsync(theirs);

        using var refused = await SaveWithArea(tap.Id, Value(theirArea.Id), "Mend the tap");
        var afterRefused = await Stored();
        using var saved = await SaveWithArea(tap.Id, Value(own), "Mend the tap");
        using var missing = await app.PostWithTokenFromAsync("/", PathOf(theirs.Id), [.. Fields("Mine now", ""), new("Area", Value(own))]);

        Assert.Contains(AreaMessage, await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(tap, afterRefused);
        Assert.Equal(HttpStatusCode.Found, saved.StatusCode);
        Assert.Equal(own, (await Stored()).AreaId);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal([theirs], await jobs.ListAsync(theirs.HouseId));
    }

    [Fact]
    public async Task AnEditIntoAnAreaThatGoesBeforeTheUpdateIsRefusedAndTheJobKeepsItsOwnArea()
    {
        var garden = await AddArea("Garden");
        var kitchen = await AddArea("Kitchen");
        var job = await AddInArea(garden, JobPriority.High);

        using var response = await SaveIntoAnAreaThatGoes(job.Id, kitchen, new KeyValuePair<string, string>("Priority", "Low"));
        var page = await response.Content.ReadAsStringAsync();

        AssertAreaGone(response, page, kitchen);
        Assert.Equal(Value(garden), Selected(page, "Area"));
        var title = Regex.Match(page, "<input id=\"Title\"[^>]*value=\"([^\"]*)\"").Groups[1].Value;
        var description = Regex.Match(page, "<textarea id=\"Description\"[^>]*>([^<]*)</textarea>").Groups[1].Value;
        Assert.Equal(("Fix gutter", "Back wall", "Low"), (title, description, Selected(page, "Priority")));
        Assert.All(["Title", "Description", "Priority"], field => Assert.DoesNotContain($"aria-describedby=\"{field}-error\"", page, StringComparison.Ordinal));
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));

        using var again = await app.PostOpenedAsync(PathOf(job.Id), TestForms.TokenIn(page), [.. Fields(title, description), new("Priority", Selected(page, "Priority")), new("Area", Selected(page, "Area"))]);

        Assert.Equal(HttpStatusCode.Found, again.StatusCode);
        Assert.Equal(job with { Title = "Fix gutter", Description = "Back wall", Priority = JobPriority.Low }, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task AnEditWithNoPriorityRefusedForAGoneAreaShowsTheJobsOwnPriority()
    {
        var garden = await AddArea("Garden");
        var kitchen = await AddArea("Kitchen");
        var job = await AddInArea(garden, JobPriority.High);

        using var response = await SaveIntoAnAreaThatGoes(job.Id, kitchen);
        var page = await response.Content.ReadAsStringAsync();

        AssertAreaGone(response, page, kitchen);
        Assert.Equal(("High", Value(garden)), (Selected(page, "Priority"), Selected(page, "Area")));
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARefusedEditShowsTheWholeHouseWhenTheJobHasNoAreaLeftToShow(bool inGarden)
    {
        var garden = await AddArea("Garden");
        var kitchen = await AddArea("Kitchen");
        var job = inGarden ? await AddInArea(garden) : tap;
        var goes = inGarden ? garden : kitchen;

        using var response = await SaveIntoAnAreaThatGoes(job.Id, goes);
        var page = await response.Content.ReadAsStringAsync();

        AssertAreaGone(response, page, goes);
        Assert.Equal("", Selected(page, "Area"));
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    private static string Value(AreaId area) => area.Value.ToString();

    private static void AssertAreaGone(HttpResponseMessage response, string page, AreaId gone)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(AreaMessage, page, StringComparison.Ordinal);
        Assert.Contains("<select id=\"Area\" name=\"Area\" aria-describedby=\"Area-error\">", page, StringComparison.Ordinal);
        Assert.DoesNotContain($"value=\"{Value(gone)}\"", page, StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> SaveIntoAnAreaThatGoes(JobId jobId, AreaId area, params KeyValuePair<string, string>[] more)
    {
        jobs.Areas = areas;
        // Loading a page lists the areas, so the token is read before the next listing is set to lose one.
        var antiforgery = TestForms.TokenIn(await Load(PathOf(jobId)).ConfigureAwait(false));
        areas.RemoveWhenListed = area;
        return await app.PostOpenedAsync(PathOf(jobId), antiforgery, [.. Fields("Fix gutter", "Back wall"), new("Area", Value(area)), .. more]).ConfigureAwait(false);
    }

    private async Task<AreaId> AddArea(string name)
    {
        var area = new Area(AreaId.New(), houseId, name);
        await areas.AddAsync(area).ConfigureAwait(false);
        return area.Id;
    }

    private async Task<Job> AddInArea(AreaId area, JobPriority priority = JobPriority.Medium)
    {
        var job = new Job(JobId.New(), houseId, "Paint shed", AccessApp.Now, Priority: priority, AreaId: area);
        await jobs.AddAsync(job).ConfigureAwait(false);
        return job;
    }

    private Task<HttpResponseMessage> SaveWithArea(JobId jobId, string area, string title, string description = "", string priority = "Medium") =>
        app.SubmitFormAsync(PathOf(jobId), [.. Fields(title, description), new("Priority", priority), new("Area", area)]);
}
