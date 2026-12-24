using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class UndoJobPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string UndoPath = "/?handler=undo";
    private const string UndoTap = "Undo Fix the leaking tap";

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
        tap = await Add("Fix the leaking tap", -3, done: true).ConfigureAwait(false);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task PressingUndoMovesTheJobBackToTheOpenListWithItsControlsAndNoMessage()
    {
        var bath = await Add("Buy new bath", -2);

        using var response = await app.PressAsync(UndoTap);
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([tap with { Done = false }, bath], await jobs.ListAsync(houseId));
        Assert.Equal(["Fix the leaking tap", "Buy new bath"], TitlesIn(page, "open-jobs"));
        Assert.Contains("aria-label=\"Edit Fix the leaking tap\">Edit</a>", page, StringComparison.Ordinal);
        Assert.Single(TestForms.FormsWithButton(page, "Mark done Fix the leaking tap"));
        Assert.Single(TestForms.FormsWithButton(page, "Delete Fix the leaking tap"));
        Assert.Matches("<main>\\s*<h1>Jobs</h1>\\s*<form\\b", page);
        Assert.Matches("</form>\\s*<ul class=\"jobs\" id=\"open-jobs\">", page);
    }

    [Fact]
    public async Task AReopenedJobTakesItsPlaceByCreationTimeNotAtTheEnd()
    {
        jobs.Remove(tap.Id);
        await Add("Paint hall", -3);
        await Add("Fix tap", -2, done: true);
        await Add("Mend gutter", -1);

        using var response = await app.PressAsync("Undo Fix tap");
        var page = await Load();

        Assert.Equal(["Paint hall", "Fix tap", "Mend gutter"], TitlesIn(page, "open-jobs"));
    }

    [Fact]
    public async Task UndoingTheOnlyDoneJobRemovesTheDoneHeadingAndList()
    {
        await Add("Buy new bath", -2);

        using var response = await app.PressAsync(UndoTap);
        var page = await Load();

        Assert.DoesNotContain("done-heading", page, StringComparison.Ordinal);
        Assert.DoesNotContain("done-jobs", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UndoingOneOfTwoDoneJobsKeepsTheDoneHeadingAndListsOnlyTheOther()
    {
        await Add("Buy new bath", -2, done: true);

        using var response = await app.PressAsync(UndoTap);
        var page = await Load();

        Assert.Contains("<h2 id=\"done-heading\">Done jobs</h2>", page, StringComparison.Ordinal);
        Assert.Equal(["Buy new bath"], TitlesIn(page, "done-jobs"));
    }

    [Fact]
    public async Task EveryDoneRowHasOneUndoFormCarryingThatJobsIdAfterTheDescriptionAndNothingElse()
    {
        var bath = await Add("Buy new bath", -2, done: true, description: "The white one.");
        var secondTap = await Add(tap.Title, -1, done: true);

        var page = await Load();
        var rows = Regex.Matches(page, "<li>(.*?)</li>", RegexOptions.Singleline);

        Assert.Equal(3, rows.Count);
        Assert.All(new[] { tap, bath, secondTap }.Zip(rows), pair =>
        {
            var row = pair.Second.Value;
            var form = Assert.Single(TestForms.FormsWithButton(row, $"Undo {pair.First.Title}"));
            Assert.Equal(UndoPath, form.Action);
            Assert.Equal(pair.First.Id.Value.ToString(), Assert.Single(form.Hidden, field => field.Key == "job").Value);
            Assert.Single(form.Hidden, field => field.Key == TestForms.TokenField);
            Assert.Equal(2, form.Hidden.Count);
            Assert.Matches($"<button type=\"submit\" class=\"job-undo\" aria-label=\"Undo {pair.First.Title}\">Undo</button>", row);
            Assert.Single(Regex.Matches(row, "<form\\b"));
            Assert.Single(Regex.Matches(row, "<button\\b"));
            Assert.DoesNotMatch("<a\\b", row);
        });
        Assert.Matches("<div class=\"job-description\">The white one.</div>\\s*<form\\b", rows[1].Value);
    }

    [Fact]
    public async Task PressingOneOfTwoUndoButtonsWithTheSameNameReopensOnlyThatRowsJob()
    {
        var secondTap = await Add(tap.Title, -2, done: true);
        var bath = await Add("Buy new bath", -1, done: true);

        using var response = await app.PressAsync(UndoTap, which: 1);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([tap, secondTap with { Done = false }, bath], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task PressingAStaleUndoButtonRedirectsWithNoMessageAndTheJobStaysOpen()
    {
        var press = await app.LoadButtonAsync(UndoTap);
        await jobs.ReopenAsync(houseId, tap.Id);

        using var response = await press();
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([tap with { Done = false }], await jobs.ListAsync(houseId));
        Assert.Matches("<main>\\s*<h1>Jobs</h1>\\s*<form\\b", page);
        Assert.Matches("</form>\\s*<ul class=\"jobs\" id=\"open-jobs\">", page);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("9b2d8c1a-7e64-4d0b-8f35-1a6c4e9d2b70")]
    public async Task UndoingWithAMissingMalformedOrUnknownIdIsNotFoundAndNothingChanges(string? posted)
    {
        KeyValuePair<string, string>[] fields = posted is null ? [] : [new("job", posted)];

        using var response = await app.SubmitFormAsync(UndoPath, fields);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AnIdInTheAddressDoesNotReopenAJobWhenTheFieldIsMissing()
    {
        using var response = await app.PostWithTokenFromAsync("/", $"{UndoPath}&job={tap.Id.Value}", []);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task UndoingAnotherHousesJobIsNotFoundAndItStaysDone()
    {
        var theirs = new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now, Done: true);
        await jobs.AddAsync(theirs);

        using var response = await app.SubmitFormAsync(UndoPath, [new("job", theirs.Id.Value.ToString())]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([theirs], await jobs.ListAsync(theirs.HouseId));
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, "not-the-token")]
    [InlineData(false, null)]
    [InlineData(false, "not-the-token")]
    public async Task UndoingWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId(bool exists, string? antiforgery)
    {
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];
        var posted = exists ? tap.Id.Value.ToString() : "abc";
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(UndoPath, UriKind.Relative)) { Content = new FormUrlEncodedContent([new("job", posted), .. forged]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task SomeoneWhoIsNotAMemberGetsTheHoldingPageAndReopensNothing()
    {
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(UndoPath, UriKind.Relative)) { Content = new FormUrlEncodedContent([new("job", tap.Id.Value.ToString())]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token(email: "stranger@example.com"));

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("invited", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    private static IEnumerable<string> TitlesIn(string page, string id) =>
        Regex.Matches(
            Regex.Match(page, $"<ul class=\"jobs\" id=\"{id}\">(.*?)</ul>", RegexOptions.Singleline).Groups[1].Value,
            "<div class=\"job-title\">(.*?)</div>").Select(title => title.Groups[1].Value);

    private async Task<Job> Add(string title, int hours, bool done = false, string? description = null)
    {
        var job = new Job(JobId.New(), houseId, title, AccessApp.Now.AddHours(hours), description, done);
        await jobs.AddAsync(job).ConfigureAwait(false);
        return job;
    }

    private async Task<string> Load()
    {
        using var response = await app.SendWithTokenAsync("/", app.Token()).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
