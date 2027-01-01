using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class RenameAreaPageTests : IAsyncLifetime, IDisposable
{
    private const string HousePath = "/test-house";

    private readonly FakeAreaRepository areas = new();
    private AccessApp app = null!;
    private HouseId houseId;
    private Area kitchen = null!;

    public static TheoryData<string?, string> RefusedNames => new()
    {
        { "", "Enter a name." },
        { "   ", "Enter a name." },
        { null, "Enter a name." },
        { new string('a', 101), "The name must be 100 characters or fewer." },
        { "whole HOUSE", "Whole house is kept for jobs with no area. Choose another name." },
        { " Garden ", "There is already an area with that name." },
        { "GARDEN", "There is already an area with that name." },
    };

    public async Task InitializeAsync()
    {
        app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IAreaRepository>(areas),
            web => web.MapGet(HousePath, async (IHouseRepository houses) => (await houses.GetHouseAsync().ConfigureAwait(false)).Id.Value),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]).ConfigureAwait(false);
        using var response = await app.SendWithTokenAsync(HousePath, app.Token()).ConfigureAwait(false);
        houseId = new HouseId(Guid.Parse((await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim('"')));
        kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        await areas.AddAsync(kitchen).ConfigureAwait(false);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task OpeningThePageShowsTheAreasNameInAFieldWithSaveAndCancel()
    {
        var page = await Load(PathOf(kitchen.Id));

        Assert.Contains("<h1>Rename area</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<label for=\"Name\">Name</label>", page, StringComparison.Ordinal);
        Assert.Contains("<input id=\"Name\" name=\"Name\" type=\"text\" value=\"Kitchen\" autocomplete=\"off\">", page, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">Save name</button>", page, StringComparison.Ordinal);
        Assert.Contains("<a class=\"cancel\" href=\"/areas\">Cancel</a>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Name-error", page, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavingANewNameStoresItTrimmedUnderTheSameIdAndRedirectsToTheAreas()
    {
        var garden = await Add("Garden");

        using var response = await Save("  Pantry  ");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/areas", response.Headers.Location?.OriginalString);
        Assert.Equal([garden, kitchen with { Name = "Pantry" }], await areas.ListAsync(houseId));
    }

    [Theory]
    [InlineData("Kitchen", "Kitchen")]
    [InlineData("kitchen", "kitchen")]
    [InlineData(" Kitchen ", "Kitchen")]
    public async Task AnAreaMayBeSavedUnderItsOwnNameOrInAnotherCase(string posted, string stored)
    {
        using var response = await Save(posted);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/areas", response.Headers.Location?.OriginalString);
        Assert.Equal([kitchen with { Name = stored }], await areas.ListAsync(houseId));
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task ANameThatBreaksTheRulesIsRefusedWithAMessageAndKeptAsPosted(string? posted, string message)
    {
        var garden = await Add("Garden");

        using var response = await app.SubmitFormAsync(PathOf(kitchen.Id), Fields(posted));
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, posted ?? "", message);
        Assert.Equal([garden, kitchen], await areas.ListAsync(houseId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ANameOf100CharactersIsSavedWithOrWithoutSpacesAroundIt(string padding)
    {
        var name = new string('a', 100);

        using var response = await Save(padding + name + padding);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal([kitchen with { Name = name }], await areas.ListAsync(houseId));
    }

    [Fact]
    public async Task ANameTakenAfterThePageWasOpenedIsAMessageOnThePage()
    {
        var antiforgery = TestForms.TokenIn(await Load(PathOf(kitchen.Id)));
        var garden = await Add("Garden");
        using var post = Post(PathOf(kitchen.Id), [.. Fields("Garden"), new(TestForms.TokenField, antiforgery)]);

        using var response = await app.SendAsync(post);
        var page = await response.Content.ReadAsStringAsync();

        AssertRefused(response, page, "Garden", "There is already an area with that name.");
        Assert.Equal([garden, kitchen], await areas.ListAsync(houseId));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("another house")]
    [InlineData("not-a-guid")]
    public async Task OpeningAnAreaTheHouseDoesNotHaveIsNotFound(string which)
    {
        var shed = await AddNextDoorsShed();

        using var response = await app.SendWithTokenAsync(PathFor(which, shed), app.Token());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("another house")]
    [InlineData("not-a-guid")]
    public async Task SavingAnAreaTheHouseDoesNotHaveIsNotFoundAndNothingIsStored(string which)
    {
        var shed = await AddNextDoorsShed();
        var path = PathFor(which, shed);

        using var good = await app.PostWithTokenFromAsync("/areas", path, Fields("Workshop"));
        using var empty = await app.PostWithTokenFromAsync("/areas", path, Fields(""));
        using var none = await app.PostWithTokenFromAsync("/areas", path, Fields(null));

        Assert.All([good, empty, none], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Equal([kitchen], await areas.ListAsync(houseId));
        Assert.Equal([shed], await areas.ListAsync(shed.HouseId));
    }

    [Fact]
    public async Task AnAreaGoneBetweenTheLookupAndTheSaveIsNotFound()
    {
        // Loading a page lists the areas, so the token is read before the next listing is set to lose one.
        var antiforgery = TestForms.TokenIn(await Load(PathOf(kitchen.Id)));
        areas.RemoveWhenListed = kitchen.Id;
        using var post = Post(PathOf(kitchen.Id), [.. Fields("Pantry"), new(TestForms.TokenField, antiforgery)]);

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await areas.ListAsync(houseId));
    }

    [Theory]
    [InlineData("kitchen", null)]
    [InlineData("kitchen", "not-the-token")]
    [InlineData("missing", null)]
    [InlineData("missing", "not-the-token")]
    [InlineData("not-a-guid", null)]
    [InlineData("not-a-guid", "not-the-token")]
    public async Task APostWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId(string which, string? antiforgery)
    {
        var path = which == "kitchen" ? PathOf(kitchen.Id) : PathFor(which, kitchen);
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];
        using var post = Post(path, [.. Fields("Pantry"), .. forged]);

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([kitchen], await areas.ListAsync(houseId));
    }

    private static void AssertRefused(HttpResponseMessage response, string page, string kept, string message)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<input id=\"Name\" name=\"Name\" type=\"text\" value=\"{kept}\" autocomplete=\"off\" aria-describedby=\"Name-error\">", page, StringComparison.Ordinal);
        Assert.Matches($"<input id=\"Name\"[^>]*>\\s*<p id=\"Name-error\" class=\"error\" role=\"alert\">{Regex.Escape(message)}</p>", page);
    }

    private static string PathOf(AreaId areaId) => $"/areas/{areaId.Value}/rename";

    private static string PathFor(string which, Area other) => which switch
    {
        "missing" => PathOf(AreaId.New()),
        "not-a-guid" => "/areas/not-a-guid/rename",
        _ => PathOf(other.Id),
    };

    private static KeyValuePair<string, string>[] Fields(string? name) => name is null ? [] : [new("Name", name)];

    private HttpRequestMessage Post(string path, KeyValuePair<string, string>[] fields)
    {
        var post = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = new FormUrlEncodedContent(fields) };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());
        return post;
    }

    private Task<HttpResponseMessage> Save(string name) => app.SubmitFormAsync(PathOf(kitchen.Id), Fields(name));

    private async Task<Area> Add(string name)
    {
        var area = new Area(AreaId.New(), houseId, name);
        await areas.AddAsync(area).ConfigureAwait(false);
        return area;
    }

    private async Task<Area> AddNextDoorsShed()
    {
        var shed = new Area(AreaId.New(), HouseId.New(), "Shed");
        await areas.AddAsync(shed).ConfigureAwait(false);
        return shed;
    }

    private async Task<string> Load(string path)
    {
        using var response = await app.SendWithTokenAsync(path, app.Token()).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
