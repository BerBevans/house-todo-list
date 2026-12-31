using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class ClearDoneJobsPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string ClearPath = "/?handler=ClearDone";
    private const string ButtonName = "Clear done jobs";

    private readonly FakeJobRepository jobs = new();
    private AccessApp app = null!;
    private HouseId houseId;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IJobRepository>(jobs),
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task PressingClearDoneJobsDeletesTheDoneJobsAndRedirectsToTheOpenOnes()
    {
        await Add("Fix the leaking tap", done: true);
        await Add("Paint hall", done: true);
        var bath = await Add("Buy new bath");

        using var response = await app.PressAsync(ButtonName);
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([bath], await jobs.ListAsync(houseId));
        Assert.Matches("</form>\\s*<a class=\"areas-link\" href=\"/areas\">Areas</a>\\s*<h2 id=\"open-heading\">Open jobs</h2>\\s*<section id=\"open-jobs\">\\s*<h3 class=\"area-name\">Whole house</h3>\\s*<ul class=\"jobs\">\\s*<li>\\s*<div class=\"job-title\">Buy new bath</div>", page);
        Assert.Single(Regex.Matches(page, "<li>"));
        Assert.DoesNotContain("done-heading", page, StringComparison.Ordinal);
        Assert.DoesNotContain("done-jobs", page, StringComparison.Ordinal);
        Assert.DoesNotContain(ButtonName, page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ThereIsNoClearButtonWhenNoJobIsDone(bool hasOpenJob)
    {
        if (hasOpenJob)
        {
            await Add("Buy new bath");
        }

        var page = await Load();

        Assert.DoesNotContain(ButtonName, page, StringComparison.Ordinal);
        Assert.DoesNotContain("job-clear\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneClearButtonSitsBetweenTheDoneHeadingAndTheDoneList()
    {
        await Add("Fix the leaking tap", done: true);
        await Add("Paint hall", done: true);

        var page = await Load();

        Assert.Single(Regex.Matches(page, ButtonName));
        Assert.Matches(
            "<h2 id=\"done-heading\">Done jobs</h2>\\s*<form method=\"post\" action=\"/\\?handler=ClearDone\">\\s*<button type=\"submit\" class=\"job-clear\">Clear done jobs</button>\\s*<input name=\"__RequestVerificationToken\"[^>]*>\\s*</form>\\s*<section id=\"done-jobs\">",
            page);
        var form = Assert.Single(TestForms.FormsWithButton(page, ButtonName));
        Assert.Equal(TestForms.TokenField, Assert.Single(form.Hidden).Key);
    }

    [Fact]
    public async Task ClearingTheLastJobsLeavesAnEmptyList()
    {
        await Add("Fix the leaking tap", done: true);

        using var response = await app.PressAsync(ButtonName);
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Contains("<p>No jobs yet.</p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("no-open-jobs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("done-heading", page, StringComparison.Ordinal);
        Assert.DoesNotContain("done-jobs", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClearingLeavesAnotherHousesDoneJobAlone()
    {
        var theirs = new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now, Done: true);
        await jobs.AddAsync(theirs);
        await Add("Fix the leaking tap", done: true);
        var bath = await Add("Buy new bath");

        using var response = await app.PressAsync(ButtonName);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([bath], await jobs.ListAsync(houseId));
        Assert.Equal([theirs], await jobs.ListAsync(theirs.HouseId));
    }

    [Fact]
    public async Task AStaleClearButtonDeletesNothingWhenNoJobIsDoneAnyMore()
    {
        var tap = await Add("Fix the leaking tap", done: true);
        var bath = await Add("Buy new bath");
        var press = await app.LoadButtonAsync(ButtonName);
        await jobs.ReopenAsync(houseId, tap.Id);

        using var response = await press();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([tap with { Done = false }, bath], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AJobMarkedDoneAfterThePageLoadedIsClearedToo()
    {
        var tap = await Add("Fix the leaking tap");
        await Add("Paint hall", done: true);
        var press = await app.LoadButtonAsync(ButtonName);
        await jobs.MarkDoneAsync(houseId, tap.Id);

        using var response = await press();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-the-token")]
    public async Task AClearWithoutAValidAntiForgeryTokenIsABadRequest(string? antiforgery)
    {
        var tap = await Add("Fix the leaking tap", done: true);
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(ClearPath, UriKind.Relative)) { Content = new FormUrlEncodedContent(forged) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task SomeoneWhoIsNotAMemberGetsTheHoldingPageAndClearsNothing()
    {
        var tap = await Add("Fix the leaking tap", done: true);
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(ClearPath, UriKind.Relative)) { Content = new FormUrlEncodedContent([]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token(email: "stranger@example.com"));

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("invited", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task TheClearButtonIsOnItsOwnLineWithAtLeast1RemAboveAndBelow()
    {
        await Add("Buy new bath");
        await Add("Fix the leaking tap", done: true);

        var page = await Load();

        Assert.Matches("id=\"done-heading\">Done jobs</h2>\\s*<form[^>]*>\\s*<button type=\"submit\" class=\"job-clear\"", page);
        Assert.Matches("</button>\\s*<input[^>]*>\\s*</form>\\s*<section id=\"done-jobs\">", page);
        Assert.Matches(@"form label, form input, form textarea, form button \{ display: block;", page);
        Assert.Contains("form button { min-height: 44px;", page, StringComparison.Ordinal);
        Assert.Contains(".job-clear { margin: 1rem 0; }", page, StringComparison.Ordinal);
    }

    private async Task<Job> Add(string title, bool done = false)
    {
        var created = AccessApp.Now.AddMinutes((await jobs.ListAsync(houseId).ConfigureAwait(false)).Count);
        var job = new Job(JobId.New(), houseId, title, created, Done: done);
        await jobs.AddAsync(job).ConfigureAwait(false);
        return job;
    }

    private async Task<string> Load()
    {
        using var response = await app.SendWithTokenAsync("/", app.Token()).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
