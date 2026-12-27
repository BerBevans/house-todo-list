using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class DoneJobPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string DonePath = "/?handler=done";

    private readonly FakeJobRepository jobs = new();
    private AccessApp app = null!;
    private HouseId houseId;
    private Job tap = null!;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IJobRepository>(jobs),
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
        tap = new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now.AddHours(-3));
        await jobs.AddAsync(tap).ConfigureAwait(false);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task PressingDoneMovesTheJobUnderDoneJobsWithOnlyAnUndoButtonAndNoMessage()
    {
        var bath = await Add("Buy new bath", -2);

        using var response = await app.PressAsync("Mark done Fix the leaking tap");
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([tap with { Done = true }, bath], await jobs.ListAsync(houseId));
        Assert.Equal(["Buy new bath"], TitlesIn(page, "open-jobs"));
        Assert.Equal(["Fix the leaking tap"], TitlesIn(page, "done-jobs"));
        var done = ListWithId(page, "done-jobs");
        Assert.Equal(["<form", "<input", "<button", "<input"], Regex.Matches(done, "<(a|button|form|input)\\b").Select(element => element.Value));
        var undo = Assert.Single(TestForms.FormsWithButton(done, "Undo Fix the leaking tap"));
        Assert.Equal(["job", TestForms.TokenField], undo.Hidden.Select(field => field.Key));
        Assert.Matches("<main>\\s*<h1>Jobs</h1>\\s*<form\\b", page);
        Assert.Matches("</form>\\s*<ul class=\"jobs\" id=\"open-jobs\">", page);
    }

    [Fact]
    public async Task OpenJobsComeFirstAndDoneJobsFollowUnderTheirOwnHeadingEachOldestFirst()
    {
        jobs.Remove(tap.Id);
        await Add("Sweep yard", -4, done: true, description: "Washer is worn.");
        await Add("Paint hall", -3);
        await Add("Clean oven", -2, done: true);
        await Add("Mend gutter", -1);

        var page = await Load();

        Assert.Equal(["Paint hall", "Mend gutter"], TitlesIn(page, "open-jobs"));
        Assert.Equal(["Sweep yard", "Clean oven"], TitlesIn(page, "done-jobs"));
        Assert.Matches("</ul>\\s*<h2 id=\"done-heading\">Done jobs</h2>\\s*<form[^>]*handler=ClearDone\">(?:(?!</form>).)*</form>\\s*<ul class=\"jobs\" id=\"done-jobs\">", page.ReplaceLineEndings(" "));
        Assert.Contains("<div class=\"job-description\">Washer is worn.</div>", ListWithId(page, "done-jobs"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryOpenRowHasItsOwnDoneFormCarryingThatJobsIdBetweenEditAndDelete()
    {
        var bath = await Add("Buy new bath", -2);
        var secondTap = await Add(tap.Title, -1);

        var page = await Load();
        var rows = Regex.Matches(page, "<li>(.*?)</li>", RegexOptions.Singleline);

        Assert.Equal(3, rows.Count);
        Assert.All(new[] { tap, bath, secondTap }.Zip(rows), pair =>
        {
            var form = Assert.Single(TestForms.FormsWithButton(pair.Second.Value, $"Mark done {pair.First.Title}"));
            Assert.Equal(DonePath, form.Action);
            Assert.Equal(pair.First.Id.Value.ToString(), Assert.Single(form.Hidden, field => field.Key == "job").Value);
            Assert.Single(form.Hidden, field => field.Key == TestForms.TokenField);
            Assert.Matches($">Edit</a>\\s*<form[^>]*>\\s*<input[^>]*>\\s*<button type=\"submit\" class=\"job-done\" aria-label=\"Mark done {pair.First.Title}\">Done</button>", pair.Second.Value);
        });
        Assert.Contains(".job-done, .job-delete { margin-top: 1rem; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PressingOneOfTwoDoneButtonsWithTheSameNameMarksOnlyThatRowsJob()
    {
        var bath = await Add("Buy new bath", -2);
        var secondTap = await Add(tap.Title, -1);

        using var response = await app.PressAsync("Mark done Fix the leaking tap", which: 1);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([tap, bath, secondTap with { Done = true }], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task WithEveryJobDoneThePageSaysThereAreNoOpenJobsAboveTheDoneGroup()
    {
        await jobs.MarkDoneAsync(houseId, tap.Id);

        var page = await Load();

        Assert.Matches("<p id=\"no-open-jobs\">No open jobs.</p>\\s*<h2 id=\"done-heading\">Done jobs</h2>", page);
        Assert.DoesNotContain("id=\"open-jobs\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("No jobs yet.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoJobsAtAllThePageSaysSoAndShowsNeitherGroup()
    {
        jobs.Remove(tap.Id);

        var page = await Load();

        Assert.Contains("No jobs yet.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("no-open-jobs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Done jobs", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoDoneJobsThereIsNoDoneHeadingOrList()
    {
        var page = await Load();

        Assert.DoesNotContain("done-heading", page, StringComparison.Ordinal);
        Assert.DoesNotContain("done-jobs", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PressingAStaleDoneButtonRedirectsWithNoMessageAndTheJobStaysDone()
    {
        var press = await app.LoadButtonAsync("Mark done Fix the leaking tap");
        await jobs.MarkDoneAsync(houseId, tap.Id);

        using var response = await press();
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([tap with { Done = true }], await jobs.ListAsync(houseId));
        Assert.Matches("<main>\\s*<h1>Jobs</h1>\\s*<form\\b", page);
        Assert.Matches("</form>\\s*<p id=\"no-open-jobs\">", page);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("9b2d8c1a-7e64-4d0b-8f35-1a6c4e9d2b70")]
    public async Task MarkingWithAMissingMalformedOrUnknownIdIsNotFoundAndNothingChanges(string? posted)
    {
        KeyValuePair<string, string>[] fields = posted is null ? [] : [new("job", posted)];

        using var response = await app.SubmitFormAsync(DonePath, fields);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task MarkingAnotherHousesJobIsNotFoundAndItStaysOpen()
    {
        var theirs = new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now);
        await jobs.AddAsync(theirs);

        using var response = await app.SubmitFormAsync(DonePath, [new("job", theirs.Id.Value.ToString())]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([theirs], await jobs.ListAsync(theirs.HouseId));
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AnIdInTheAddressDoesNotMarkAJobWhenTheFieldIsMissing()
    {
        using var response = await app.PostWithTokenFromAsync("/", $"{DonePath}&job={tap.Id.Value}", []);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, "not-the-token")]
    [InlineData(false, null)]
    [InlineData(false, "not-the-token")]
    public async Task MarkingWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId(bool exists, string? antiforgery)
    {
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];

        using var response = await PostDone(exists ? tap.Id.Value.ToString() : "abc", app.Token(), forged);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task PressingAStaleDeleteButtonDeletesAJobSinceMarkedDone()
    {
        var press = await app.LoadButtonAsync("Delete Fix the leaking tap");
        await jobs.MarkDoneAsync(houseId, tap.Id);

        using var response = await press();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task SomeoneWhoIsNotAMemberGetsTheHoldingPageAndMarksNothing()
    {
        using var response = await PostDone(tap.Id.Value.ToString(), app.Token(email: "stranger@example.com"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("invited", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    private static string ListWithId(string page, string id) =>
        Regex.Match(page, $"<ul class=\"jobs\" id=\"{id}\">(.*?)</ul>", RegexOptions.Singleline).Groups[1].Value;

    private static IEnumerable<string> TitlesIn(string page, string id) =>
        Regex.Matches(ListWithId(page, id), "<div class=\"job-title\">(.*?)</div>").Select(title => title.Groups[1].Value);

    private async Task<Job> Add(string title, int hours, bool done = false, string? description = null)
    {
        var job = new Job(JobId.New(), houseId, title, AccessApp.Now.AddHours(hours), description, done);
        await jobs.AddAsync(job).ConfigureAwait(false);
        return job;
    }

    private async Task<HttpResponseMessage> PostDone(string job, string token, params KeyValuePair<string, string>[] more)
    {
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(DonePath, UriKind.Relative)) { Content = new FormUrlEncodedContent([new("job", job), .. more]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", token);
        return await app.SendAsync(post).ConfigureAwait(false);
    }

    private async Task<string> Load()
    {
        using var response = await app.SendWithTokenAsync("/", app.Token()).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
