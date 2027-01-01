using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed partial class JobsPageTests
{
    private const string AreaMessage = "<p id=\"Area-error\" class=\"error\" role=\"alert\">Choose an area from the list.</p>";

    [Fact]
    public async Task TheAddFormHasAnAreaDropdownOfTheHousesAreasByNameWithWholeHouseSelected()
    {
        var shed = await AddArea("Shed");
        var garden = await AddArea("garden");
        var bathroom = await AddArea("Bathroom");
        await areas.AddAsync(new Area(AreaId.New(), HouseId.New(), "Attic"));

        var page = await Load();

        Assert.Matches("""(?s)<select id="Priority".*?</select>\s*<label for="Area">Area</label>\s*<select id="Area" name="Area">.*?</select>\s*<button type="submit">Add job</button>""", page);
        Assert.Equal(["=Whole house", $"{bathroom}=Bathroom", $"{garden}=garden", $"{shed}=Shed"], Options(page, "Area"));
        Assert.Equal("", Selected(page, "Area"));
        Assert.DoesNotContain("id=\"Area-error\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHouseWithNoAreasIsOfferedOnlyTheWholeHouse()
    {
        var page = await Load();

        Assert.Equal(["=Whole house"], Options(page, "Area"));
        Assert.Equal("", Selected(page, "Area"));
    }

    [Fact]
    public async Task EachJobIsStoredInTheChosenAreaAndTheFormGoesBackToItsDefaults()
    {
        var garden = await AddArea("Garden");
        var shed = await AddArea("Shed");

        using var gutter = await SubmitWithArea(garden, "Fix gutter");
        var afterGutter = await Load();
        using var door = await SubmitWithArea(shed, "Paint door");
        var afterDoor = await Load();

        Assert.All([gutter, door], response => Assert.Equal(HttpStatusCode.Found, response.StatusCode));
        Assert.All([gutter, door], response => Assert.Equal("/", response.Headers.Location?.OriginalString));
        var stored = await jobs.ListAsync(houseId);
        Assert.Equal(garden, Assert.Single(stored, job => job.Title == "Fix gutter").AreaId?.Value.ToString());
        Assert.Equal(shed, Assert.Single(stored, job => job.Title == "Paint door").AreaId?.Value.ToString());
        Assert.All([afterGutter, afterDoor], page => Assert.Equal(("", "Medium"), (Selected(page, "Area"), Selected(page, "Priority"))));
    }

    [Fact]
    public async Task AnEmptyAreaOrNoAreaFieldAddsAJobForTheWholeHouse()
    {
        await AddArea("Garden");

        using var empty = await SubmitWithArea("", "Fix gutter");
        using var missing = await Submit("Paint door");

        Assert.All([empty, missing], response => Assert.Equal(HttpStatusCode.Found, response.StatusCode));
        Assert.All([empty, missing], response => Assert.Equal("/", response.Headers.Location?.OriginalString));
        Assert.Equal([null, null], (await jobs.ListAsync(houseId)).Select(job => job.AreaId));
    }

    [Fact]
    public async Task AnAreaThatIsNotExactlyOneOfTheOptionsAddsNothing()
    {
        var garden = new AreaId(Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"));
        await areas.AddAsync(new Area(garden, houseId, "Garden"));
        var others = new Area(AreaId.New(), HouseId.New(), "Attic");
        await areas.AddAsync(others);
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Old job", AccessApp.Now));
        var own = garden.Value.ToString();
        string[] refused =
        [
            others.Id.Value.ToString(), Guid.NewGuid().ToString(), "garden", "1", " ",
            own.ToUpperInvariant(), garden.Value.ToString("B"), garden.Value.ToString("N"), own + " ",
        ];

        foreach (var posted in refused)
        {
            using var response = await SubmitWithArea(posted, "Fix gutter");

            Assert.Equal((posted, HttpStatusCode.OK), (posted, response.StatusCode));
            Assert.Equal("Old job", Assert.Single(await jobs.ListAsync(houseId)).Title);
        }
    }

    [Fact]
    public async Task ARefusedAreaIsExplainedAndTheOtherFieldsAreKept()
    {
        await AddArea("Garden");

        using var response = await SubmitWithArea(Guid.NewGuid().ToString(), "Fix gutter", "Back wall", "High");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains(AreaMessage, page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Area-error\"", AreaField(page), StringComparison.Ordinal);
        Assert.Equal("", Selected(page, "Area"));
        Assert.Contains("value=\"Fix gutter\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains(">Back wall</textarea>", page, StringComparison.Ordinal);
        Assert.Equal("High", Selected(page, "Priority"));
        Assert.All([TitleField(page), DescriptionField(page), PriorityField(page)], field => Assert.DoesNotContain("aria-describedby", field, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARefusedTitleKeepsTheChosenArea()
    {
        await AddArea("Garden");
        var shed = await AddArea("Shed");

        using var response = await SubmitWithArea(shed, "");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Equal(shed, Selected(page, "Area"));
        Assert.DoesNotContain("id=\"Area-error\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", AreaField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TitleDescriptionPriorityAndAreaProblemsAreAllReportedAndNothingIsAdded()
    {
        await AddArea("Garden");

        using var response = await SubmitWithArea("nonsense", "", new string('d', Job.DescriptionMaxLength + 1), "Urgent");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Contains("The description must be 2,000 characters or fewer.", page, StringComparison.Ordinal);
        Assert.Contains(PriorityMessage, page, StringComparison.Ordinal);
        Assert.Contains(AreaMessage, page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Title-error\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Description-error\"", DescriptionField(page), StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Priority-error\"", PriorityField(page), StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Area-error\"", AreaField(page), StringComparison.Ordinal);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AnAddIntoAnAreaThatGoesBeforeTheJobIsStoredIsRefusedLikeAnyOtherBadArea()
    {
        var garden = await AddArea("Garden");
        jobs.Areas = areas;
        // Loading a page lists the areas, so the token is read before the next listing is set to lose one.
        var antiforgery = TestForms.TokenIn(await Load());
        areas.RemoveWhenListed = new AreaId(Guid.Parse(garden));

        using var response = await app.PostOpenedAsync("/", antiforgery, [new("Title", "Fix gutter"), new("Description", "Back wall"), new("Priority", "Low"), new("Area", garden)]);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(AreaMessage, page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Area-error\"", AreaField(page), StringComparison.Ordinal);
        Assert.Equal("", Selected(page, "Area"));
        Assert.Equal(["=Whole house"], Options(page, "Area"));
        Assert.Contains("value=\"Fix gutter\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains(">Back wall</textarea>", page, StringComparison.Ordinal);
        Assert.Equal("Low", Selected(page, "Priority"));
        Assert.All([TitleField(page), DescriptionField(page), PriorityField(page)], field => Assert.DoesNotContain("aria-describedby", field, StringComparison.Ordinal));
        Assert.Empty(await jobs.ListAsync(houseId));
        Assert.DoesNotContain(">Fix gutter</div>", page, StringComparison.Ordinal);
    }

    private static string AreaField(string page) => Field(page, "<select[^>]*\\bid=\"Area\"[^>]*>");

    internal static string Dropdown(string page, string id) =>
        Assert.Single(Regex.Matches(page, $"<select[^>]*\\bid=\"{id}\"[^>]*>.*?</select>", RegexOptions.Singleline)).Value;

    internal static IEnumerable<string> Options(string page, string id) =>
        Regex.Matches(Dropdown(page, id), "<option value=\"([^\"]*)\"[^>]*>([^<]*)</option>")
            .Select(option => $"{option.Groups[1].Value}={option.Groups[2].Value}");

    internal static string Selected(string page, string id) =>
        Assert.Single(Regex.Matches(Dropdown(page, id), "<option value=\"([^\"]*)\" selected=\"selected\">")).Groups[1].Value;

    private async Task<string> AddArea(string name)
    {
        var area = new Area(AreaId.New(), houseId, name);
        await areas.AddAsync(area).ConfigureAwait(false);
        return area.Id.Value.ToString();
    }

    private Task<HttpResponseMessage> SubmitWithArea(string area, string title, string description = "", string priority = "Medium") =>
        app.SubmitFormAsync("/", [new("Title", title), new("Description", description), new("Priority", priority), new("Area", area)]);
}
