using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed partial class EditJobPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string OtherOwner = "owner2@example.com";

    private readonly FakeJobRepository jobs = new();
    private AccessApp app = null!;
    private HouseId houseId;
    private Job tap = null!;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IJobRepository>(jobs).AddSingleton<IAreaRepository>(areas),
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings, $"--Members:1:Email={OtherOwner}", "--Members:1:Role=Owner"]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
        tap = new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now.AddHours(-2), "Washer is worn.");
        await jobs.AddAsync(tap).ConfigureAwait(false);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task TheEditLinkOnTheListOpensAFormHoldingTheJobsText()
    {
        var link = Regex.Match(await Load("/"), "<a class=\"job-edit\" href=\"([^\"]*)\" aria-label=\"Edit Fix the leaking tap\">Edit</a>");

        var page = await Load(link.Groups[1].Value);

        Assert.Equal(PathOf(tap.Id), link.Groups[1].Value);
        Assert.Contains("<h1>Edit job</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<label for=\"Title\">Title</label>", page, StringComparison.Ordinal);
        Assert.Matches("<input id=\"Title\" name=\"Title\" type=\"text\" value=\"Fix the leaking tap\"", page);
        Assert.Contains("<label for=\"Description\">Description (optional)</label>", page, StringComparison.Ordinal);
        Assert.Matches("<textarea id=\"Description\"[^>]*>Washer is worn.</textarea>", page);
        Assert.Matches("<button type=\"submit\">Save changes</button>", page);
    }

    [Fact]
    public async Task TheDescriptionFieldIsEmptyForAJobWithoutOne()
    {
        var bare = new Job(JobId.New(), houseId, "Mow the lawn", AccessApp.Now);
        await jobs.AddAsync(bare);

        var page = await Load(PathOf(bare.Id));

        Assert.Matches("<textarea id=\"Description\"[^>]*></textarea>", page);
    }

    [Fact]
    public async Task MarkupInAJobIsShownAsTextInBothFields()
    {
        var marked = new Job(JobId.New(), houseId, "\"><b>Tap</b>", AccessApp.Now, "</textarea><b>Note</b>");
        await jobs.AddAsync(marked);

        var page = await Load(PathOf(marked.Id));

        Assert.Contains("value=\"&quot;&gt;&lt;b&gt;Tap&lt;/b&gt;\"", page, StringComparison.Ordinal);
        Assert.Contains(">&lt;/textarea&gt;&lt;b&gt;Note&lt;/b&gt;</textarea>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavingChangesTheTextAndKeepsTheJobsPlaceIdAndCreatedTime()
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Older job", AccessApp.Now.AddHours(-3)));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Newer job", AccessApp.Now.AddHours(-1)));

        using var response = await Save(tap.Id, "Mend the tap", "New washer bought");
        var page = await Load("/");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal(tap with { Title = "Mend the tap", Description = "New washer bought" }, await Stored());
        Assert.Matches(@">Mend the tap</div>\s*<div class=""job-priority"">Medium priority</div>\s*<div class=""job-description"">New washer bought</div>", page);
        Assert.True(page.IndexOf("Older job", StringComparison.Ordinal) < page.IndexOf("Mend the tap", StringComparison.Ordinal));
        Assert.True(page.IndexOf("Mend the tap", StringComparison.Ordinal) < page.IndexOf("Newer job", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \r\n \r\n ")]
    public async Task AnEmptiedDescriptionIsRemovedAndTheListShowsOnlyTheTitle(string typed)
    {
        await Save(tap.Id, tap.Title, typed);
        var page = await Load("/");

        Assert.Null((await Stored()).Description);
        Assert.Contains(">Fix the leaking tap</div>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("job-description\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLongestTitleAndDescriptionAreSavedTrimmed()
    {
        var title = new string('a', Job.TitleMaxLength);
        var description = new string('d', Job.DescriptionMaxLength);

        using var response = await Save(tap.Id, $"  {title}  ", $"  {description}  ");

        var stored = await Stored();
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal((title, description), (stored.Title, stored.Description));
    }

    [Fact]
    public async Task ALineBreakIsSavedAsOneCharacter()
    {
        var typed = new string('a', Job.DescriptionMaxLength - 2) + "\r\nb";

        using var response = await Save(tap.Id, tap.Title, typed);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(typed.Replace("\r\n", "\n", StringComparison.Ordinal), (await Stored()).Description);
    }

    [Fact]
    public async Task ARefusedTitleShowsItsMessageKeepsBothFieldsAndSavesNothing()
    {
        using var response = await Save(tap.Id, "", "Needs doing soon");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<p id=\"Title-error\" class=\"error\" role=\"alert\">Enter a title.</p>", page, StringComparison.Ordinal);
        Assert.Matches("<input id=\"Title\"[^>]*value=\"\"[^>]*aria-describedby=\"Title-error\"", page);
        Assert.Matches("<textarea id=\"Description\"[^>]*>Needs doing soon</textarea>", page);
        Assert.Equal(tap, await Stored());
    }

    [Theory]
    [InlineData(201, 0)]
    [InlineData(0, 2001)]
    [InlineData(201, 2001)]
    public async Task TextThatIsTooLongShowsAMessageBesideEachRefusedField(int titleLength, int descriptionLength)
    {
        var title = titleLength == 0 ? "  Kept title  " : new string('b', titleLength);
        var description = descriptionLength == 0 ? "  Kept note  " : new string('d', descriptionLength);

        using var response = await Save(tap.Id, title, description);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(titleLength > 0, page.Contains("<p id=\"Title-error\" class=\"error\" role=\"alert\">The title must be 200 characters or fewer.</p>", StringComparison.Ordinal));
        Assert.Equal(titleLength > 0, page.Contains("aria-describedby=\"Title-error\"", StringComparison.Ordinal));
        Assert.Equal(titleLength > 0, Regex.IsMatch(page, "<input id=\"Title\"[^>]* aria-describedby=\"Title-error\">\\s*<p id=\"Title-error\""));
        Assert.Equal(descriptionLength > 0, page.Contains("<p id=\"Description-error\" class=\"error\" role=\"alert\">The description must be 2,000 characters or fewer.</p>", StringComparison.Ordinal));
        Assert.Equal(descriptionLength > 0, page.Contains("aria-describedby=\"Description-error\"", StringComparison.Ordinal));
        Assert.Equal(descriptionLength > 0, Regex.IsMatch(page, "<textarea id=\"Description\"[^>]* aria-describedby=\"Description-error\">[^<]*</textarea>\\s*<p id=\"Description-error\""));
        Assert.Contains($"value=\"{title}\"", page, StringComparison.Ordinal);
        Assert.Contains($">{description}</textarea>", page, StringComparison.Ordinal);
        Assert.Equal(tap, await Stored());
    }

    [Fact]
    public async Task SavingWithoutAChangeRedirectsAndLeavesTheJobAsItWas()
    {
        using var response = await Save(tap.Id, tap.Title, tap.Description!);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal(tap, await Stored());
    }

    [Fact]
    public async Task CancelLinksToTheList()
    {
        var page = await Load(PathOf(tap.Id));

        Assert.Contains("<a class=\"cancel\" href=\"/\">Cancel</a>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpeningADoneJobIsRefusedWithAMessageALinkToTheListAndNoForm()
    {
        await jobs.MarkDoneAsync(houseId, tap.Id);

        using var response = await app.SendWithTokenAsync(PathOf(tap.Id), app.Token());
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("<h1>Edit job</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<p id=\"job-done\" class=\"error\" role=\"alert\">This job is done. Bring it back from the list to edit it.</p>", page, StringComparison.Ordinal);
        Assert.Contains("<a class=\"cancel\" href=\"/\">Back to the list</a>", page, StringComparison.Ordinal);
        Assert.All(["<form", "<input", "<textarea", "<label", "<button", ">Cancel<"], absent => Assert.DoesNotContain(absent, page, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(0, 0)]
    [InlineData(201, 0)]
    [InlineData(4, 2001)]
    [InlineData(0, 2001)]
    [InlineData(201, 2001)]
    public async Task SavingADoneJobIsRefusedWhateverWasTypedAndTheJobIsAsItWas(int titleLength, int descriptionLength)
    {
        await jobs.MarkDoneAsync(houseId, tap.Id);

        using var response = await app.PostWithTokenFromAsync("/", PathOf(tap.Id), Fields(new string('b', titleLength), new string('d', descriptionLength)));

        await AssertRefusedSave(response);
        Assert.Equal(tap with { Done = true }, await Stored());
    }

    [Fact]
    public async Task SavingAJobMarkedDoneSinceThePageWasOpenedIsRefusedAndKeepsTheOldText()
    {
        var token = app.Token();
        var antiforgery = TestForms.TokenIn(await Load(PathOf(tap.Id), token));
        await jobs.MarkDoneAsync(houseId, tap.Id);

        using var response = await PostOpened("Mend the tap", antiforgery, token);

        await AssertRefusedSave(response);
        Assert.Equal(tap with { Done = true }, await Stored());
    }

    [Fact]
    public async Task AJobMarkedDoneBetweenTheFindAndTheUpdateIsRefusedAndNothingIsStored()
    {
        jobs.MarkDoneWhenFound = true;

        using var response = await app.PostWithTokenFromAsync("/", PathOf(tap.Id), Fields("Mend the tap", ""));

        await AssertRefusedSave(response);
        Assert.Equal(tap with { Done = true }, await Stored());
    }

    [Fact]
    public async Task AJobBroughtBackCanBeEditedAgain()
    {
        await jobs.MarkDoneAsync(houseId, tap.Id);
        await jobs.ReopenAsync(houseId, tap.Id);

        var page = await Load(PathOf(tap.Id));
        using var response = await Save(tap.Id, "Mend the tap", "New washer bought");

        Assert.Matches("<input id=\"Title\"[^>]*value=\"Fix the leaking tap\"", page);
        Assert.Matches("<button type=\"submit\">Save changes</button>", page);
        Assert.DoesNotContain("id=\"job-done\"", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal(tap with { Title = "Mend the tap", Description = "New washer bought" }, await Stored());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("another house")]
    [InlineData("another house, done")]
    [InlineData("abc")]
    public async Task AJobTheHouseDoesNotHaveIsNotFoundAndNothingIsStored(string which)
    {
        var theirs = new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now, Done: which == "another house, done");
        await jobs.AddAsync(theirs);
        var path = which switch
        {
            "missing" => PathOf(JobId.New()),
            "abc" => "/jobs/abc/edit",
            _ => PathOf(theirs.Id),
        };

        using var opened = await app.SendWithTokenAsync(path, app.Token());
        using var valid = await app.PostWithTokenFromAsync("/", path, Fields("Mine now", ""));
        using var invalid = await app.PostWithTokenFromAsync("/", path, Fields("", ""));

        Assert.All([opened, valid, invalid], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Equal(tap, await Stored());
        Assert.Equal([theirs], await jobs.ListAsync(theirs.HouseId));
    }

    [Theory]
    [InlineData("Mend the tap")]
    [InlineData("")]
    public async Task SavingAJobRemovedSinceThePageWasOpenedIsNotFound(string title)
    {
        await Load(PathOf(tap.Id));
        jobs.Remove(tap.Id);

        using var response = await app.PostWithTokenFromAsync("/", PathOf(tap.Id), Fields(title, ""));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AJobRemovedBetweenTheFindAndTheUpdateIsNotFound()
    {
        jobs.RemoveWhenFound = true;

        using var response = await app.PostWithTokenFromAsync("/", PathOf(tap.Id), Fields("Mend the tap", ""));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SomeoneWhoIsNotAMemberCanNeitherOpenNorSaveTheEditPage(bool done)
    {
        if (done)
        {
            await jobs.MarkDoneAsync(houseId, tap.Id);
        }

        var token = app.Token(email: "stranger@example.com");
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(PathOf(tap.Id), UriKind.Relative)) { Content = new FormUrlEncodedContent(Fields("Mine now", "")) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", token);

        using var opened = await app.SendWithTokenAsync(PathOf(tap.Id), token);
        using var saved = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.Forbidden, opened.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, saved.StatusCode);
        Assert.Equal(tap with { Done = done }, await Stored());
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, "not-the-token")]
    [InlineData(false, null)]
    [InlineData(false, "not-the-token")]
    public async Task APostWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId(bool exists, string? antiforgery)
    {
        var path = exists ? PathOf(tap.Id) : "/jobs/abc/edit";
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = new FormUrlEncodedContent([.. Fields("Mine now", ""), .. forged]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(tap, await Stored());
    }

    [Fact]
    public async Task WhenTwoMembersHaveTheSameJobOpenTheLastSaveWins()
    {
        var (member, otherMember) = (app.Token(), app.Token(email: OtherOwner));
        var form = TestForms.TokenIn(await Load(PathOf(tap.Id), member));
        var otherForm = TestForms.TokenIn(await Load(PathOf(tap.Id), otherMember));

        using var first = await PostOpened("First title", form, member);
        using var second = await PostOpened("Second title", otherForm, otherMember);

        Assert.Equal(HttpStatusCode.Found, first.StatusCode);
        Assert.Equal(HttpStatusCode.Found, second.StatusCode);
        Assert.Equal("Second title", (await Stored()).Title);
    }

    [Fact]
    public async Task TheEditAndCancelLinksAreBigTapTargetsAndTheEditFormUsesTheFormStyles()
    {
        var list = await Load("/");
        var edit = await Load(PathOf(tap.Id));

        const string Rule = ".job-edit, .cancel { display: inline-flex; align-items: center; min-height: 44px; min-width: 44px; }";
        Assert.Contains(Rule, list, StringComparison.Ordinal);
        Assert.Contains(Rule, edit, StringComparison.Ordinal);
        Assert.Contains("form input, form textarea { width: 100%; min-height: 44px;", edit, StringComparison.Ordinal);
        Assert.Contains("form button { min-height: 44px;", edit, StringComparison.Ordinal);
        Assert.Contains("form label, form input, form textarea, form button { display: block; box-sizing: border-box; font-size: 1rem; }", edit, StringComparison.Ordinal);
        Assert.Contains(".job-title { overflow-wrap: anywhere; }", list, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-the-token")]
    public async Task APostToADoneJobWithoutAValidAntiForgeryTokenIsABadRequest(string? antiforgery)
    {
        await jobs.MarkDoneAsync(houseId, tap.Id);
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(PathOf(tap.Id), UriKind.Relative)) { Content = new FormUrlEncodedContent([.. Fields("Mine now", ""), .. forged]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(tap with { Done = true }, await Stored());
    }

    private static async Task AssertRefusedSave(HttpResponseMessage response)
    {
        var page = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("<p id=\"job-done\" class=\"error\" role=\"alert\">This job is done. Bring it back from the list to edit it. Nothing was saved.</p>", page, StringComparison.Ordinal);
        Assert.All(["<form", "-error\"", "Enter a title.", "characters or fewer"], absent => Assert.DoesNotContain(absent, page, StringComparison.Ordinal));
    }

    private static string PathOf(JobId jobId) => $"/jobs/{jobId.Value}/edit";

    private static KeyValuePair<string, string>[] Fields(string title, string description) => [new("Title", title), new("Description", description)];

    private Task<HttpResponseMessage> Save(JobId jobId, string title, string description) =>
        app.SubmitFormAsync(PathOf(jobId), Fields(title, description));

    private async Task<HttpResponseMessage> PostOpened(string title, string antiforgery, string token)
    {
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(PathOf(tap.Id), UriKind.Relative)) { Content = new FormUrlEncodedContent([.. Fields(title, ""), new(TestForms.TokenField, antiforgery)]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", token);
        return await app.SendAsync(post).ConfigureAwait(false);
    }

    private async Task<Job> Stored() => (await jobs.FindAsync(houseId, tap.Id).ConfigureAwait(false))!;

    private async Task<string> Load(string path, string? token = null)
    {
        using var response = await app.SendWithTokenAsync(path, token ?? app.Token()).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
