using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed partial class AreasPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";
    private const string AreasPath = "/areas";
    private const string OtherOwner = "owner2@example.com";

    private readonly FakeAreaRepository areas = new();
    private readonly FakeJobRepository jobs = new();
    private AccessApp app = null!;
    private HouseId houseId;

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services =>
            {
                services.AddSingleton<IAreaRepository>(areas);
                services.AddSingleton<IJobRepository>(jobs);
            },
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings, $"--Members:1:Email={OtherOwner}", "--Members:1:Role=Owner"]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Theory]
    [InlineData(null, "<p>No jobs yet.</p>")]
    [InlineData(false, "<h2 id=\"open-heading\">Open jobs</h2>")]
    [InlineData(true, "<p id=\"no-open-jobs\">")]
    public async Task TheJobsPageLinksToTheAreasBetweenTheAddFormAndTheJobs(bool? done, string follows)
    {
        if (done is { } isDone)
        {
            await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix the leaking tap", AccessApp.Now, Done: isDone));
        }

        var page = await Load("/");

        Assert.Matches("<main>\\s*<h1>Jobs</h1>\\s*<form\\b", page);
        Assert.Matches($"Add job</button>(?:(?!</form>).|\\s)*</form>\\s*<a class=\"areas-link\" href=\"/areas\">Areas</a>\\s*{Regex.Escape(follows)}", page);
    }

    [Fact]
    public async Task AHouseWithNoAreasShowsTheFormTheWayBackAndSaysThereAreNone()
    {
        var page = await Load(AreasPath);

        Assert.Contains("<h1>Areas</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<label for=\"Name\">Name</label>", page, StringComparison.Ordinal);
        Assert.Matches("<input id=\"Name\" name=\"Name\" type=\"text\" autocomplete=\"off\">", page);
        Assert.Contains(">Add area</button>", page, StringComparison.Ordinal);
        Assert.Contains("<a class=\"back-link\" href=\"/\">Back to the jobs</a>", page, StringComparison.Ordinal);
        Assert.Contains("<p id=\"no-areas\">No areas yet.</p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"areas\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyThisHousesAreasAreListedInTheOrderTheRepositoryGivesThem()
    {
        await Add("Kitchen");
        await Add("Bathroom 2");
        await areas.AddAsync(new Area(AreaId.New(), HouseId.New(), "Attic"));
        await Add("Garden");

        var page = await Load(AreasPath);

        Assert.Equal(["Bathroom 2", "Garden", "Kitchen"], Listed(page));
        Assert.DoesNotContain("Attic", page, StringComparison.Ordinal);
        Assert.DoesNotContain("no-areas", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddingAnAreaSavesItAndRedirectsToTheListWithAnEmptyField()
    {
        using var response = await Post("Bathroom 2");
        var page = await Load(AreasPath);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(AreasPath, response.Headers.Location?.OriginalString);
        Assert.Equal((houseId, "Bathroom 2"), Assert.Single(areas.Added.Select(area => (area.HouseId, area.Name))));
        Assert.Equal(["Bathroom 2"], Listed(page));
        Assert.Matches("<input id=\"Name\" name=\"Name\" type=\"text\" autocomplete=\"off\">", page);
    }

    [Fact]
    public async Task TheNameIsTrimmedBeforeItIsSavedAndListed()
    {
        using var response = await Post("  Garden  ");
        var page = await Load(AreasPath);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("Garden", Assert.Single(areas.Added).Name);
        Assert.Equal(["Garden"], Listed(page));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnEmptyNameIsRefusedAndKeptAsPosted(string name)
    {
        using var response = await Post(name);
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, name, "Enter a name.");
        Assert.Empty(areas.Added);
    }

    [Fact]
    public async Task APostWithNoNameFieldIsRefusedAsEmpty()
    {
        using var response = await app.SubmitFormAsync(AreasPath, []);
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, "", "Enter a name.");
        Assert.Empty(areas.Added);
    }

    [Fact]
    public async Task ANameOver100CharactersIsRefusedAndKept()
    {
        var name = new string('a', 101);

        using var response = await Post(name);
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, name, "The name must be 100 characters or fewer.");
        Assert.Empty(areas.Added);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ANameOf100CharactersIsAddedWithOrWithoutSpacesAroundIt(string padding)
    {
        var name = new string('a', 100);

        using var response = await Post(padding + name + padding);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(name, Assert.Single(areas.Added).Name);
    }

    [Fact]
    public async Task ANameTheHouseHasIsRefusedAndTheAreasStayListed()
    {
        await Add("Bathroom 2");
        await Add("Garden");
        areas.TakenNames.Add("Garden");

        using var response = await Post(" Garden ");
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, " Garden ", "There is already an area with that name.");
        Assert.Equal(2, areas.Added.Count);
        Assert.Equal(["Bathroom 2", "Garden"], Listed(page));
        Assert.DoesNotContain("no-areas", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WholeHouseIsRefusedWithAMessageOnTheNameFieldAndNothingIsStored()
    {
        using var response = await Post("whole HOUSE");
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, "whole HOUSE", "Whole house is kept for jobs with no area. Choose another name.");
        Assert.Empty(areas.Added);
        Assert.Contains("<p id=\"no-areas\">No areas yet.</p>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANameThatExtendsWholeHouseIsAddedAndListedWithNoMessage()
    {
        using var response = await Post("Whole house extension");
        var page = await Load(AreasPath);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(AreasPath, response.Headers.Location?.OriginalString);
        Assert.Equal(["Whole house extension"], Listed(page));
        Assert.DoesNotContain("class=\"error\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAreaAlreadyNamedWholeHouseIsStillListed()
    {
        await Add("Whole house");

        var page = await Load(AreasPath);

        Assert.Equal(["Whole house"], Listed(page));
    }

    [Fact]
    public async Task ANameTakenAfterThePageLoadedIsAMessageOnThePage()
    {
        using var loaded = await app.SendWithTokenAsync(AreasPath, app.Token());
        var antiforgery = TestForms.TokenIn(await loaded.Content.ReadAsStringAsync());
        areas.TakenNames.Add("Garden");
        using var content = new FormUrlEncodedContent([new("Name", "Garden"), new(TestForms.TokenField, antiforgery)]);
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(AreasPath, UriKind.Relative)) { Content = content };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var response = await app.SendAsync(post);
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, "Garden", "There is already an area with that name.");
    }

    [Theory]
    [InlineData("/", "areas-link", "Areas")]
    [InlineData(AreasPath, "back-link", "Back to the jobs")]
    public async Task TheLinksBetweenThePagesAreAtLeast44PixelsHighAndWide(string path, string linkClass, string text)
    {
        var page = await Load(path);

        Assert.Matches($"<a class=\"{linkClass}\" href=\"[^\"]*\">{text}</a>", page);
        Assert.Contains(".areas-link, .back-link { display: inline-flex; align-items: center; min-height: 44px; min-width: 44px; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALongAreaNameWithNoSpacesWrapsAnywhere()
    {
        await Add(new string('a', 100));

        var page = await Load(AreasPath);

        Assert.Contains($"<span class=\"area-name\">{new string('a', 100)}</span>", page, StringComparison.Ordinal);
        Assert.Contains(".area-name { overflow-wrap: anywhere; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachAreaIsListedAsItsNameThenARenameLinkThenADeleteForm()
    {
        await Add("Kitchen");
        await Add("Garden");

        var page = await Load(AreasPath);

        var item = "<li>\\s*<span class=\"area-name\">{0}</span>\\s*<a [^>]*>Rename</a>\\s*<form [^>]*>(?:(?!</form>|<button)[\\s\\S])*<button [^>]*>Delete</button>(?:(?!</form>|<button)[\\s\\S])*</form>\\s*</li>\\s*";
        var items = string.Format(CultureInfo.InvariantCulture, item, "Garden") + string.Format(CultureInfo.InvariantCulture, item, "Kitchen");
        Assert.Matches($"^\\s*{items}$", AreaList(page));
    }

    [Fact]
    public async Task EachRenameLinkGoesToTheRenamePageOfItsAreaAndOnlyThisHousesAreasHaveOne()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var attic = new Area(AreaId.New(), HouseId.New(), "Attic");
        await areas.AddAsync(kitchen);
        await areas.AddAsync(garden);
        await areas.AddAsync(attic);

        var page = await Load(AreasPath);

        Assert.Matches($">Kitchen</span>\\s*<a [^>]*href=\"/areas/{kitchen.Id.Value}/rename\"[^>]*>Rename</a>", page);
        Assert.Matches($">Garden</span>\\s*<a [^>]*href=\"/areas/{garden.Id.Value}/rename\"[^>]*>Rename</a>", page);
        Assert.Equal(2, Regex.Count(page, ">Rename</a>"));
        Assert.DoesNotContain(attic.Id.Value.ToString(), page, StringComparison.Ordinal);
        Assert.DoesNotContain("Attic", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Kitchen")]
    [InlineData("Garden")]
    public async Task EachRenameLinkAndDeleteButtonIsNamedAfterTheAreaOfItsItem(string name)
    {
        await Add("Kitchen");
        await Add("Garden");

        var page = await Load(AreasPath);

        Assert.Matches(
            $">{name}</span>\\s*<a [^>]*aria-label=\"Rename {name}\"[^>]*>Rename</a>\\s*<form [^>]*>\\s*<input [^>]*>\\s*<button [^>]*aria-label=\"Delete {name}\"[^>]*>Delete</button>",
            page);
    }

    [Fact]
    public async Task AnAreaNameWithMarkupCharactersIsShownAsText()
    {
        var area = new Area(AreaId.New(), houseId, "Bath & <b>Loo</b>");
        await areas.AddAsync(area);

        var page = await Load(AreasPath);

        const string encoded = "Bath &amp; &lt;b&gt;Loo&lt;/b&gt;";
        Assert.Contains($"<span class=\"area-name\">{encoded}</span>", page, StringComparison.Ordinal);
        Assert.Matches($"<a [^>]*href=\"/areas/{area.Id.Value}/rename\" aria-label=\"Rename {Regex.Escape(encoded)}\">Rename</a>", page);
        Assert.DoesNotContain("<b>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRenameLinksAreAtLeast44PixelsHighAndWide()
    {
        await Add("Kitchen");

        var page = await Load(AreasPath);

        Assert.Matches("<a class=\"area-rename\" [^>]*>Rename</a>", page);
        Assert.Contains(".area-rename { display: inline-flex; align-items: center; min-height: 44px; min-width: 44px; }", page, StringComparison.Ordinal);
        Assert.Contains(".job-edit, .cancel { display: inline-flex; align-items: center; min-height: 44px; min-width: 44px; }", page, StringComparison.Ordinal);
        Assert.Contains(".areas-link, .back-link { display: inline-flex; align-items: center; min-height: 44px; min-width: 44px; }", page, StringComparison.Ordinal);
        Assert.Contains(".area-name { overflow-wrap: anywhere; }", page, StringComparison.Ordinal);
    }

    private static void AssertRefused(HttpResponseMessage response, string page, string kept, string message)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches($"<input id=\"Name\" name=\"Name\" type=\"text\" value=\"{kept}\" autocomplete=\"off\" aria-describedby=\"Name-error\">", page);
        Assert.Matches($"<input id=\"Name\"[^>]*>\\s*<p id=\"Name-error\" class=\"error\" role=\"alert\">{Regex.Escape(message)}</p>", page);
    }

    private static string AreaList(string page) =>
        Regex.Match(page, "<ul class=\"areas\" id=\"areas\">(.*?)</ul>", RegexOptions.Singleline).Groups[1].Value;

    private static IEnumerable<string> Listed(string page) =>
        Regex.Matches(AreaList(page), "<span class=\"area-name\">(.*?)</span>")
            .Select(item => item.Groups[1].Value);

    private Task<HttpResponseMessage> Post(string name) => app.SubmitFormAsync(AreasPath, [new("Name", name)]);

    private Task<bool> Add(string name) => areas.AddAsync(new Area(AreaId.New(), houseId, name));

    private async Task<string> Load(string path)
    {
        using var response = await app.SendWithTokenAsync(path, app.Token()).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
