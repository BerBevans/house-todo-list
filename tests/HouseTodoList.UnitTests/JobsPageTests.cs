using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class JobsPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string OtherOwner = "owner2@example.com";

    private static readonly string[] InOrder = ["First job", "Second job", "Third job"];

    private readonly FakeJobRepository jobs = new();
    private AccessApp app = null!;
    private HouseId houseId;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IJobRepository>(jobs),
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
        Assert.Contains("<li class=\"job-title\">Fix the leaking tap</li>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("No jobs yet.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobOf200CharactersShowsWhole()
    {
        var title = new string('a', Job.TitleMaxLength);

        await Submit(title);

        Assert.Contains($">{title}</li>", await Load(), StringComparison.Ordinal);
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
        Assert.Contains($"value=\"{typed}\"", page, StringComparison.Ordinal);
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
    public async Task TheListShowsEveryJobOldestFirst()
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
        Assert.Contains("form input { width: 100%; min-height: 44px;", page, StringComparison.Ordinal);
        Assert.Contains("form button { min-height: 44px;", page, StringComparison.Ordinal);
        Assert.Contains(".job-title { overflow-wrap: anywhere; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFormsOwnStyleRuleSizesItsTextInRem()
    {
        var page = await Load();

        var rule = Regex.Match(page, @"form label, form input, form button \{([^}]*)\}");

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
        Assert.Contains("value=\"\"", page, StringComparison.Ordinal);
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

    private Task<HttpResponseMessage> Submit(string title) => app.SubmitFormAsync("/", [new KeyValuePair<string, string>("Title", title)]);

    private async Task<string> Load(string? token = null)
    {
        using var response = await app.SendWithTokenAsync("/", token ?? app.Token()).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
