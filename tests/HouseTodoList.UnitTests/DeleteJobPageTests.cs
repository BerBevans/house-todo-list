using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class DeleteJobPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string DeletePath = "/?handler=delete";
    private const string OtherOwner = "owner2@example.com";

    private readonly FakeJobRepository jobs = new();
    private AccessApp app = null!;
    private HouseId houseId;
    private Job tap = null!;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IJobRepository>(jobs),
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings, $"--Members:1:Email={OtherOwner}", "--Members:1:Role=Owner"]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
        tap = new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now.AddHours(-3));
        await jobs.AddAsync(tap).ConfigureAwait(false);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task PressingDeleteRemovesTheJobAndRedirectsToTheListWithNoMessage()
    {
        var bath = new Job(JobId.New(), houseId, "Buy new bath", AccessApp.Now);
        await jobs.AddAsync(bath);

        using var response = await app.PressAsync("Delete Fix the leaking tap");
        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal([bath], await jobs.ListAsync(houseId));
        Assert.DoesNotContain("Fix the leaking tap", page, StringComparison.Ordinal);
        Assert.Contains("Buy new bath", page, StringComparison.Ordinal);
        Assert.Matches("<main>\\s*<h1>Jobs</h1>\\s*<form\\b", page);
        Assert.Matches("</form>\\s*<a class=\"areas-link\" href=\"/areas\">Areas</a>\\s*<h2 id=\"open-heading\">Open jobs</h2>\\s*<section id=\"open-jobs\">", page);
    }

    [Fact]
    public async Task EveryRowHasItsOwnDeleteFormCarryingThatJobsId()
    {
        var bath = new Job(JobId.New(), houseId, "Buy new bath", AccessApp.Now.AddHours(-2));
        var secondTap = new Job(JobId.New(), houseId, tap.Title, AccessApp.Now.AddHours(-1));
        await jobs.AddAsync(bath);
        await jobs.AddAsync(secondTap);

        var rows = Regex.Matches(await Load(), "<li>(.*?)</li>", RegexOptions.Singleline);

        Assert.Equal(3, rows.Count);
        Assert.All(new[] { tap, bath, secondTap }.Zip(rows), pair =>
        {
            var form = Assert.Single(TestForms.FormsWithButton(pair.Second.Value, $"Delete {pair.First.Title}"));
            Assert.Equal(DeletePath, form.Action);
            Assert.Equal(pair.First.Id.Value.ToString(), Assert.Single(form.Hidden, field => field.Key == "job").Value);
            Assert.Matches($"<button type=\"submit\"[^>]*aria-label=\"Delete {pair.First.Title}\">Delete</button>", pair.Second.Value);
        });
    }

    [Fact]
    public async Task PressingOneOfTwoButtonsWithTheSameNameDeletesOnlyThatRowsJob()
    {
        var bath = new Job(JobId.New(), houseId, "Buy new bath", AccessApp.Now.AddHours(-2));
        var secondTap = new Job(JobId.New(), houseId, tap.Title, AccessApp.Now.AddHours(-1));
        await jobs.AddAsync(bath);
        await jobs.AddAsync(secondTap);

        using var response = await app.PressAsync("Delete Fix the leaking tap", which: 1);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([tap, bath], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AMemberCanDeleteAJobTheOtherMemberAdded()
    {
        using var added = await app.SubmitFormAsync("/", [new("Title", "Buy new bath"), new("Description", "")]);

        using var response = await app.PressAsync("Delete Buy new bath", token: app.Token(email: OtherOwner));

        Assert.Equal(HttpStatusCode.Found, added.StatusCode);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task DeletingAJobThatIsAlreadyGoneIsNotFoundAndTheOtherJobsStay()
    {
        using var response = await app.SubmitFormAsync(DeletePath, [new("job", JobId.New().Value.ToString())]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task DeletingAnotherHousesJobIsNotFoundAndItStays()
    {
        var theirs = new Job(JobId.New(), HouseId.New(), "Neighbours job", AccessApp.Now);
        await jobs.AddAsync(theirs);

        using var response = await app.SubmitFormAsync(DeletePath, [new("job", theirs.Id.Value.ToString())]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([theirs], await jobs.ListAsync(theirs.HouseId));
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task TheAddFormStillAddsAJobWhenTheListIsOpenAtTheDeleteAddress()
    {
        using var list = await app.SendWithTokenAsync(DeletePath, app.Token());
        var addForm = Regex.Match(await list.Content.ReadAsStringAsync(), "<form\\b([^>]*)>(?:(?!</form>).)*>Add job</button>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains("action=\"/\"", addForm, StringComparison.Ordinal);

        using var response = await app.PostWithTokenFromAsync(DeletePath, "/", [new("Title", "Buy new bath"), new("Description", "")]);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([tap.Title, "Buy new bath"], (await jobs.ListAsync(houseId)).Select(job => job.Title));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public async Task DeletingWithAMissingOrMalformedIdIsNotFoundAndNothingIsDeleted(string? posted)
    {
        KeyValuePair<string, string>[] fields = posted is null ? [] : [new("job", posted)];

        using var response = await app.SubmitFormAsync(DeletePath, fields);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AnIdInTheAddressDoesNotStandInForTheMissingField()
    {
        using var response = await app.PostWithTokenFromAsync("/", $"{DeletePath}&job={tap.Id.Value}", []);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, "not-the-token")]
    [InlineData(false, null)]
    [InlineData(false, "not-the-token")]
    public async Task ADeleteWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId(bool exists, string? antiforgery)
    {
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];

        using var response = await PostDelete(exists ? tap.Id.Value.ToString() : "abc", app.Token(), forged);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task SomeoneWhoIsNotAMemberGetsTheHoldingPageAndDeletesNothing()
    {
        using var response = await PostDelete(tap.Id.Value.ToString(), app.Token(email: "stranger@example.com"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("invited", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal([tap], await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task TheDeleteButtonIsOnItsOwnLineAtLeast1RemBelowTheDoneButton()
    {
        var page = await Load();

        Assert.Matches(">Done</button>\\s*(<input[^>]*>\\s*)?</form>\\s*<form[^>]*>\\s*<input[^>]*>\\s*<button type=\"submit\" class=\"job-delete\"", page);
        Assert.Matches(@"form label, form input, form textarea, form button \{ display: block;", page);
        Assert.Contains("form button { min-height: 44px;", page, StringComparison.Ordinal);
        Assert.Contains(".job-delete { margin-top: 1rem; }", page, StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> PostDelete(string job, string token, params KeyValuePair<string, string>[] more)
    {
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(DeletePath, UriKind.Relative)) { Content = new FormUrlEncodedContent([new("job", job), .. more]) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", token);
        return await app.SendAsync(post).ConfigureAwait(false);
    }

    private async Task<string> Load()
    {
        using var response = await app.SendWithTokenAsync("/", app.Token()).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
