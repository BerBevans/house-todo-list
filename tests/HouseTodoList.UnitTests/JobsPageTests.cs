using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed partial class JobsPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string OtherOwner = "owner2@example.com";

    private static readonly string[] InOrder = ["First job", "Second job", "Third job"];

    private readonly FakeJobRepository jobs = new();
    private readonly FakeAreaRepository areas = new();
    private AccessApp app = null!;
    private HouseId houseId;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services =>
            {
                services.AddSingleton<IJobRepository>(jobs);
                services.AddSingleton<IAreaRepository>(areas);
            },
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings, $"--Members:1:Email={OtherOwner}", "--Members:1:Role=Owner"]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task AddingAJobRedirectsBackAndTheListShowsIt()
    {
        using var response = await Submit("Fix the leaking tap");
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Contains("<div class=\"job-title\">Fix the leaking tap</div>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("No jobs yet.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobOf200CharactersShowsWhole()
    {
        var title = new string('a', Job.TitleMaxLength);

        await Submit(title);

        Assert.Contains($">{title}</div>", await Load(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnEmptyTitleShowsTheMessageKeepsWhatWasTypedAndStillListsTheJobs(string typed)
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now));

        using var response = await Submit(typed);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Contains($"value=\"{typed}\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains("Fix the leaking tap", page, StringComparison.Ordinal);
        Assert.Single(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ATitleThatIsTooLongShowsTheMessageKeepsWhatWasTypedAndStillListsTheJobs()
    {
        var typed = new string('b', Job.TitleMaxLength + 1);
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now));

        using var response = await Submit(typed);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The title must be 200 characters or fewer.", page, StringComparison.Ordinal);
        Assert.Contains($"value=\"{typed}\"", page, StringComparison.Ordinal);
        Assert.Contains("Fix the leaking tap", page, StringComparison.Ordinal);
        Assert.Single(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task TheListShowsJobsOfOnePriorityOldestFirst()
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Second job", AccessApp.Now.AddHours(-2)));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Third job", AccessApp.Now.AddHours(-1)));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "First job", AccessApp.Now.AddHours(-3)));

        var page = await Load();

        var positions = InOrder.Select(title => page.IndexOf(title, StringComparison.Ordinal)).ToList();
        Assert.All(positions, position => Assert.True(position > 0));
        Assert.Equal(positions.Order(), positions);
    }

    [Fact]
    public async Task AHouseWithNoJobsSaysSo()
    {
        Assert.Contains("No jobs yet.", await Load(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobOneOwnerAddsShowsForTheOtherOnTheirNextLoad()
    {
        var before = await Load(app.Token(email: OtherOwner));

        await Submit("Buy new bath");
        var after = await Load(app.Token(email: OtherOwner));

        Assert.DoesNotContain("Buy new bath", before, StringComparison.Ordinal);
        Assert.Contains("Buy new bath", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MarkupInATitleIsShownAsText()
    {
        await Submit("<b>Tap</b>");

        var page = await Load();

        Assert.Contains("&lt;b&gt;Tap&lt;/b&gt;", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Tap</b>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAddedJobIsStoredWithTheMembersHouseAndTheClocksTimeAndAnotherHousesJobsAreNotListed()
    {
        await jobs.AddAsync(new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now.AddHours(-1)));

        await Submit("Our job");
        var page = await Load();

        var stored = Assert.Single(await jobs.ListAsync(houseId));
        Assert.Equal(("Our job", AccessApp.Now), (stored.Title, stored.Created));
        Assert.Contains("Our job", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Neighbours job", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePageStatesAPhoneLayoutWithRemTextAndBigTapTargets()
    {
        var page = await Load();

        Assert.Contains("name=\"viewport\"", page, StringComparison.Ordinal);
        Assert.Contains("form input, form textarea { width: 100%; min-height: 44px;", page, StringComparison.Ordinal);
        Assert.Contains("form button { min-height: 44px;", page, StringComparison.Ordinal);
        Assert.Contains(".job-title { overflow-wrap: anywhere; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDescriptionFieldIsATextAreaCoveredByTheFormsRulesAndTheDescriptionKeepsItsLineBreaksAndWrapsLongWords()
    {
        var page = await Load();

        var field = Regex.Match(page, "<textarea[^>]*>");
        var description = Regex.Match(page, @"\.job-description \{([^}]*)\}");
        Assert.True(field.Success);
        Assert.Contains("name=\"Description\"", field.Value, StringComparison.Ordinal);
        Assert.Contains("<label for=\"Description\">Description (optional)</label>", page, StringComparison.Ordinal);
        Assert.Matches(@"form label, form input, form textarea, form button \{[^}]*font-size: 1rem", page);
        Assert.Matches(@"form input, form textarea \{[^}]*width: 100%; min-height: 44px", page);
        Assert.True(description.Success);
        Assert.Contains("white-space: pre-line", description.Groups[1].Value, StringComparison.Ordinal);
        Assert.Contains("overflow-wrap: anywhere", description.Groups[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobAddedWithADescriptionShowsItUnderItsTitle()
    {
        using var response = await Submit("Fix the leaking tap", "Washer is worn. Check the stopcock too.");
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Contains(
            "<div class=\"job-title\">Fix the leaking tap</div>\n                    <div class=\"job-priority\">Medium priority</div>\n                        <div class=\"job-description\">Washer is worn. Check the stopcock too.</div>",
            page.ReplaceLineEndings("\n"),
            StringComparison.Ordinal);
        Assert.Equal("Washer is worn. Check the stopcock too.", Assert.Single(await jobs.ListAsync(houseId)).Description);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \r\n  ")]
    public async Task AJobAddedWithABlankDescriptionHasNoneAndShowsOnlyItsTitle(string typed)
    {
        await Submit("Fix the leaking tap", typed);

        var page = await Load();

        Assert.Null(Assert.Single(await jobs.ListAsync(houseId)).Description);
        Assert.Contains("<div class=\"job-title\">Fix the leaking tap</div>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("job-description\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionIsTrimmedAndItsLineBreaksAreKeptAndShownOnSeparateLines()
    {
        await Submit("Fix the leaking tap", "  Line one\r\nLine two  ");

        var page = await Load();

        Assert.Equal("Line one\nLine two", Assert.Single(await jobs.ListAsync(houseId)).Description);
        Assert.Contains("<div class=\"job-description\">Line one&#xA;Line two</div>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionOf2000CharactersIsAddedAndShownWhole()
    {
        var description = new string('d', Job.DescriptionMaxLength);

        using var response = await Submit("Fix the leaking tap", description);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Contains($">{description}</div>", await Load(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionThatIsTooLongShowsTheMessageBesideItsFieldKeepsBothFieldsAndStillListsTheJobs()
    {
        var typed = new string('d', Job.DescriptionMaxLength + 1);
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now));

        using var response = await Submit("Mend the fence", typed);
        var page = await response.Content.ReadAsStringAsync();

        var field = page.IndexOf("name=\"Description\"", StringComparison.Ordinal);
        var message = page.IndexOf("The description must be 2,000 characters or fewer.", StringComparison.Ordinal);
        var button = page.IndexOf("Add job", StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(field >= 0);
        Assert.True(field < message);
        Assert.True(message < button);
        Assert.Contains($">{typed}</textarea>", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Mend the fence\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Enter a title.", page, StringComparison.Ordinal);
        Assert.Contains("Fix the leaking tap", page, StringComparison.Ordinal);
        Assert.Single(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ARefusedTitleKeepsTheDescription()
    {
        using var response = await Submit("", "Needs doing soon");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("The description must be", page, StringComparison.Ordinal);
        Assert.Contains(">Needs doing soon</textarea>", page, StringComparison.Ordinal);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ARefusedTitleAndARefusedDescriptionShowTheirMessagesBesideTheirOwnFields()
    {
        var typed = new string('d', Job.DescriptionMaxLength + 1);

        using var response = await Submit("", typed);
        var page = await response.Content.ReadAsStringAsync();

        var title = page.IndexOf("name=\"Title\"", StringComparison.Ordinal);
        var titleMessage = page.IndexOf("Enter a title.", StringComparison.Ordinal);
        var description = page.IndexOf("name=\"Description\"", StringComparison.Ordinal);
        var descriptionMessage = page.IndexOf("The description must be 2,000 characters or fewer.", StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(title < titleMessage);
        Assert.True(titleMessage < description);
        Assert.True(description < descriptionMessage);
        Assert.Contains($">{typed}</textarea>", page, StringComparison.Ordinal);
        Assert.Contains("value=\"\"", TitleField(page), StringComparison.Ordinal);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task MarkupInADescriptionIsShownAsText()
    {
        await Submit("Fix the leaking tap", "<i>Soon</i>");

        var page = await Load();

        Assert.Contains("&lt;i&gt;Soon&lt;/i&gt;", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<i>Soon</i>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnotherHousesDescriptionIsNotShown()
    {
        await jobs.AddAsync(new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now, "Neighbours secret"));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Our job", AccessApp.Now, "Our note"));

        var page = await Load();

        Assert.Contains("Our note", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Neighbours", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFormsOwnStyleRuleSizesItsTextInRem()
    {
        var page = await Load();

        var rule = Regex.Match(page, @"form label, form input, form textarea, form button \{([^}]*)\}");

        Assert.True(rule.Success);
        Assert.Contains("font-size: 1rem", rule.Groups[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFormHasASubmitButtonLabelledAddJob()
    {
        var page = await Load();

        var form = Regex.Match(page, "<form[^>]*>(.*?)</form>", RegexOptions.Singleline);

        Assert.True(form.Success);
        Assert.Matches("<button[^>]*type=\"submit\"[^>]*>Add job</button>", form.Groups[1].Value);
    }

    [Fact]
    public async Task TheFormComesAfterTheHeadingAndBeforeEveryJob()
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Second job", AccessApp.Now.AddHours(-2)));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Third job", AccessApp.Now.AddHours(-1)));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "First job", AccessApp.Now.AddHours(-3)));

        var page = await Load();

        var heading = page.IndexOf("<h1>Jobs</h1>", StringComparison.Ordinal);
        var field = page.IndexOf("name=\"Title\"", StringComparison.Ordinal);
        var button = page.IndexOf("Add job", StringComparison.Ordinal);
        var positions = InOrder.Select(title => page.IndexOf(title, StringComparison.Ordinal)).ToList();
        Assert.True(heading >= 0);
        Assert.True(heading < field);
        Assert.True(field < button);
        Assert.All(positions, position => Assert.True(button < position));
        Assert.Equal(positions.Order(), positions);
    }

    [Fact]
    public async Task TheFormComesBeforeTheTextForAHouseWithNoJobs()
    {
        var page = await Load();

        var button = page.IndexOf("Add job", StringComparison.Ordinal);
        var none = page.IndexOf("No jobs yet.", StringComparison.Ordinal);
        Assert.True(button >= 0);
        Assert.True(button < none);
    }

    [Fact]
    public async Task ARefusedAddShowsItsMessageAndTheFieldAboveTheList()
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now));

        using var response = await Submit("");
        var page = await response.Content.ReadAsStringAsync();

        var message = page.IndexOf("Enter a title.", StringComparison.Ordinal);
        var field = page.IndexOf("name=\"Title\"", StringComparison.Ordinal);
        var job = page.IndexOf("Fix the leaking tap", StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(field >= 0);
        Assert.True(field < message);
        Assert.True(message < job);
        Assert.Contains("value=\"\"", TitleField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APostWithTheTokenFromTheLoadedPageAddsTheJobAndOneWithoutItIsRefused()
    {
        using var page = await app.SendWithTokenAsync("/", app.Token());
        using var body = new FormUrlEncodedContent([new KeyValuePair<string, string>("Title", "No token")]);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/", UriKind.Relative)) { Content = body };
        request.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var refused = await app.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Empty(await jobs.ListAsync(houseId));

        using var accepted = await Submit("With token");

        Assert.Equal(HttpStatusCode.Found, accepted.StatusCode);
        Assert.Equal("With token", Assert.Single(await jobs.ListAsync(houseId)).Title);
    }

    [Fact]
    public async Task AJobAddedWithSpacesAroundItsTextIsStoredTidiedAndRedirectsBack()
    {
        using var response = await Submit("  Clear gutters  ", "  Front\r\nBack  ");

        var stored = Assert.Single(await jobs.ListAsync(houseId));
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal(("Clear gutters", "Front\nBack"), (stored.Title, stored.Description));
    }

    [Fact]
    public async Task AnEmptyTitleMessageIsTiedToTheTitleFieldOnly()
    {
        using var response = await Submit("", "Needs doing soon");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("<p id=\"Title-error\" class=\"error\" role=\"alert\">Enter a title.</p>", page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Title-error\"", TitleField(page), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", DescriptionField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionMessageIsTiedToTheDescriptionFieldOnly()
    {
        using var response = await Submit("Mend the fence", new string('d', Job.DescriptionMaxLength + 1));
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("<p id=\"Description-error\" class=\"error\" role=\"alert\">The description must be 2,000 characters or fewer.</p>", page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Description-error\"", DescriptionField(page), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", TitleField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithBothMessagesEachFieldPointsAtItsOwn()
    {
        using var response = await Submit(new string('b', Job.TitleMaxLength + 1), new string('d', Job.DescriptionMaxLength + 1));
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("<p id=\"Title-error\" class=\"error\" role=\"alert\">The title must be 200 characters or fewer.</p>", page, StringComparison.Ordinal);
        Assert.Contains("<p id=\"Description-error\" class=\"error\" role=\"alert\">The description must be 2,000 characters or fewer.</p>", page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Title-error\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Description-error\"", DescriptionField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFreshlyLoadedPageTiesNoMessageToEitherField()
    {
        var page = await Load();

        Assert.DoesNotContain("aria-describedby", TitleField(page), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", DescriptionField(page), StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"Title-error\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"Description-error\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryOpenAndDoneJobShowsItsPriorityUnderItsTitle()
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix gutter", AccessApp.Now.AddHours(-4), Priority: JobPriority.High));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Paint shed", AccessApp.Now.AddHours(-3), Priority: JobPriority.Low));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Buy bath", AccessApp.Now.AddHours(-2), "The white one.", Done: true, Priority: JobPriority.Medium));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Older job", AccessApp.Now.AddHours(-1)));

        var page = await Load();

        Assert.Contains("High priority", Row(page, "open-jobs", "Fix gutter"), StringComparison.Ordinal);
        Assert.Contains("Low priority", Row(page, "open-jobs", "Paint shed"), StringComparison.Ordinal);
        Assert.Contains("Medium priority", Row(page, "open-jobs", "Older job"), StringComparison.Ordinal);
        var done = Row(page, "done-jobs", "Buy bath");
        var priority = done.IndexOf("Medium priority", StringComparison.Ordinal);
        Assert.True(done.IndexOf("Buy bath", StringComparison.Ordinal) < priority);
        Assert.True(priority < done.IndexOf("The white one.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AJobsPriorityStillShowsAfterItIsEditedMarkedDoneAndBroughtBack()
    {
        var gutter = new Job(JobId.New(), houseId, "Fix gutter", AccessApp.Now, Priority: JobPriority.High);
        await jobs.AddAsync(gutter);

        using var saved = await app.SubmitFormAsync($"/jobs/{gutter.Id.Value}/edit", [new("Title", "Mend gutter"), new("Description", "At the back")]);
        var edited = await Load();
        using var marked = await app.PressAsync("Mark done Mend gutter");
        var done = await Load();
        using var undone = await app.PressAsync("Undo Mend gutter");
        var reopened = await Load();

        Assert.Contains("High priority", Row(edited, "open-jobs", "Mend gutter"), StringComparison.Ordinal);
        Assert.Contains("High priority", Row(done, "done-jobs", "Mend gutter"), StringComparison.Ordinal);
        Assert.Contains("High priority", Row(reopened, "open-jobs", "Mend gutter"), StringComparison.Ordinal);
    }

    private static string Row(string page, string listId, string title)
    {
        var list = Regex.Match(page, $"<ul class=\"jobs\" id=\"{listId}\">(.*?)</ul>", RegexOptions.Singleline).Groups[1].Value;
        return Assert.Single(
            Regex.Matches(list, "<li>(.*?)</li>", RegexOptions.Singleline).Select(row => row.Value),
            row => row.Contains($">{title}</div>", StringComparison.Ordinal));
    }

    private static string TitleField(string page) => Field(page, "<input[^>]*\\bid=\"Title\"[^>]*>");

    private static string DescriptionField(string page) => Field(page, "<textarea[^>]*\\bid=\"Description\"[^>]*>");

    private static string Field(string page, string pattern)
    {
        var field = Regex.Match(page, pattern);
        Assert.True(field.Success);
        return field.Value;
    }

    private Task<HttpResponseMessage> Submit(string title, string description = "") =>
        app.SubmitFormAsync("/", [new KeyValuePair<string, string>("Title", title), new KeyValuePair<string, string>("Description", description)]);

    private async Task<string> Load(string? token = null)
    {
        using var response = await app.SendWithTokenAsync("/", token ?? app.Token()).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
