using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed partial class AreasPageTests
{
    private const string DeletePath = "/areas?handler=delete";

    [Fact]
    public async Task PressingDeleteRemovesTheAreaAndRedirectsToTheListWithNoMessage()
    {
        await Add("Kitchen");
        await Add("Garden");

        using var response = await app.PressAsync("Delete Kitchen", pagePath: AreasPath);
        var page = await Load(AreasPath);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(AreasPath, response.Headers.Location?.OriginalString);
        Assert.Equal(["Garden"], areas.Added.Select(area => area.Name));
        Assert.Equal(["Garden"], Listed(page));
        Assert.DoesNotContain("Kitchen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"error\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMemberCanDeleteAnAreaTheOtherMemberAdded()
    {
        using var added = await Post("Garden");

        using var response = await app.PressAsync("Delete Garden", token: app.Token(email: OtherOwner), pagePath: AreasPath);

        Assert.Equal(HttpStatusCode.Found, added.StatusCode);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Empty(areas.Added);
    }

    [Fact]
    public async Task EachItemHasItsOwnDeleteFormCarryingThatAreasIdAndOnlyThisHousesAreasHaveOne()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var bathroom = new Area(AreaId.New(), houseId, "Bathroom 2");
        await areas.AddAsync(kitchen);
        await areas.AddAsync(garden);
        await areas.AddAsync(new Area(AreaId.New(), HouseId.New(), "Attic"));
        await areas.AddAsync(bathroom);

        var page = await Load(AreasPath);
        var items = Regex.Matches(page, "<li>(.*?)</li>", RegexOptions.Singleline);

        Assert.Equal(3, items.Count);
        Assert.Equal(3, Regex.Count(page, ">Delete</button>"));
        Assert.All(new[] { bathroom, garden, kitchen }.Zip(items), pair =>
        {
            var form = Assert.Single(TestForms.FormsWithButton(pair.Second.Value, $"Delete {pair.First.Name}"));
            Assert.Equal(DeletePath, form.Action);
            Assert.Equal(pair.First.Id.Value.ToString(), Assert.Single(form.Hidden, field => field.Key == "area").Value);
            Assert.Contains(form.Hidden, field => field.Key == TestForms.TokenField);
        });
    }

    [Fact]
    public async Task PressingOneAreasButtonDeletesThatAreaOnly()
    {
        await Add("Kitchen");
        await Add("Garden");
        await Add("Bathroom 2");

        using var response = await app.PressAsync("Delete Garden", pagePath: AreasPath);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(["Kitchen", "Bathroom 2"], areas.Added.Select(area => area.Name));
    }

    [Fact]
    public async Task DeletingAnAreaThatIsAlreadyGoneIsNotFoundAndTheOtherAreasStay()
    {
        await Add("Kitchen");
        await Add("Garden");

        using var response = await app.SubmitFormAsync(DeletePath, [new("area", AreaId.New().Value.ToString())]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(["Kitchen", "Garden"], areas.Added.Select(area => area.Name));
    }

    [Fact]
    public async Task DeletingAnotherHousesAreaIsNotFoundAndItStays()
    {
        var theirs = new Area(AreaId.New(), HouseId.New(), "Attic");
        await areas.AddAsync(theirs);
        await Add("Kitchen");

        using var response = await app.SubmitFormAsync(DeletePath, [new("area", theirs.Id.Value.ToString())]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(theirs, areas.Added);
        Assert.Equal(2, areas.Added.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public async Task DeletingAnAreaWithAMissingOrMalformedIdIsNotFoundAndNothingIsDeleted(string? posted)
    {
        await Add("Kitchen");
        KeyValuePair<string, string>[] fields = posted is null ? [] : [new("area", posted)];

        using var response = await app.SubmitFormAsync(DeletePath, fields);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Kitchen", Assert.Single(areas.Added).Name);
    }

    [Fact]
    public async Task AnAreaIdInTheAddressDoesNotStandInForTheMissingField()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        await areas.AddAsync(kitchen);

        using var response = await app.PostWithTokenFromAsync(AreasPath, $"{DeletePath}&area={kitchen.Id.Value}", []);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([kitchen], areas.Added);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, "not-the-token")]
    [InlineData(false, null)]
    [InlineData(false, "not-the-token")]
    public async Task AnAreaDeleteWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId(bool exists, string? antiforgery)
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        await areas.AddAsync(kitchen);
        KeyValuePair<string, string>[] forged = antiforgery is null ? [] : [new(TestForms.TokenField, antiforgery)];
        using var content = new FormUrlEncodedContent([new("area", exists ? kitchen.Id.Value.ToString() : "abc"), .. forged]);
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(DeletePath, UriKind.Relative)) { Content = content };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token());

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([kitchen], areas.Added);
    }

    [Fact]
    public async Task SomeoneWhoIsNotAMemberGetsTheHoldingPageAndDeletesNoArea()
    {
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        await areas.AddAsync(kitchen);
        using var content = new FormUrlEncodedContent([new("area", kitchen.Id.Value.ToString())]);
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri(DeletePath, UriKind.Relative)) { Content = content };
        post.Headers.Add("Cf-Access-Jwt-Assertion", app.Token(email: "stranger@example.com"));

        using var response = await app.SendAsync(post);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("invited", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal([kitchen], areas.Added);
    }

    [Fact]
    public async Task TheAreaDeleteButtonIsOnItsOwnLineAtLeast1RemBelowTheRenameLink()
    {
        await Add("Kitchen");

        var page = await Load(AreasPath);

        Assert.Matches(">Rename</a>\\s*<form [^>]*>\\s*<input [^>]*>\\s*<button type=\"submit\" class=\"area-delete\"", page);
        Assert.Matches(@"form label, form input, form textarea, form button \{ display: block;", page);
        Assert.Contains("form button { min-height: 44px; min-width: 44px;", page, StringComparison.Ordinal);
        Assert.Contains(".area-delete { margin-top: 1rem; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAddFormStillAddsAnAreaWhenTheListIsOpenAtTheDeleteAddress()
    {
        using var list = await app.SendWithTokenAsync(DeletePath, app.Token());
        var addForm = Regex.Match(await list.Content.ReadAsStringAsync(), "<form\\b([^>]*)>(?:(?!</form>).)*>Add area</button>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains($"action=\"{AreasPath}\"", addForm, StringComparison.Ordinal);

        using var response = await app.PostWithTokenFromAsync(DeletePath, AreasPath, [new("Name", "Cellar")]);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(AreasPath, response.Headers.Location?.OriginalString);
        Assert.Equal(["Cellar"], Listed(await Load(AreasPath)));
    }
}
