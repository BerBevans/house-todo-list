using System.Net;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;

namespace HouseTodoList.UnitTests;

public sealed class MembershipGateTests
{
    private const string Logout = "/cdn-cgi/access/logout";
    private const string NotInvited = "haven't been invited to a house yet";

    private static readonly string[] HouseSettings =
    [
        .. AccessApp.Settings(),
        "--Members:0:Email=owner1@example.com",
        "--Members:0:Role=Owner",
        "--Members:1:Email=helper@example.com",
        "--Members:1:Role=Helper",
    ];

    [Theory]
    [InlineData("owner1@example.com")]
    [InlineData("  Owner1@Example.COM ")]
    [InlineData("helper@example.com")]
    public async Task AMemberGetsTheHomePageWithTheirEmailAndASignOutLink(string email)
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendWithTokenAsync("/", app.Token(email: email));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(email, body, StringComparison.Ordinal);
        Assert.Contains(Logout, body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/not-invited")]
    [InlineData("/nope")]
    public async Task ANonMemberGetsTheHoldingPageAndA403WithNothingAboutTheHouse(string path)
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendWithTokenAsync(path, app.Token(email: "stranger@example.com"));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Contains("stranger@example.com", body, StringComparison.Ordinal);
        Assert.Contains(NotInvited, body, StringComparison.Ordinal);
        Assert.Contains(Logout, body, StringComparison.Ordinal);
        Assert.DoesNotContain("owner1@example.com", body, StringComparison.Ordinal);
        Assert.DoesNotContain("helper@example.com", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANonMemberIsRefusedOnEveryPathBeforeAnyHandlerRuns()
    {
        var runs = 0;
        using var app = await AccessApp.StartAsync(web => web.MapPost("/probe", () => ++runs), HouseSettings);
        var token = app.Token(email: "stranger@example.com");

        using var unknown = await app.SendWithTokenAsync("/nope", token);
        using var post = await app.SendAsync("/probe", HttpMethod.Post, (AccessAuthentication.TokenHeader, token));

        Assert.Equal(HttpStatusCode.Forbidden, unknown.StatusCode);
        Assert.Null(unknown.Headers.Location);
        Assert.Contains(NotInvited, await unknown.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        Assert.Null(post.Headers.Location);
        Assert.Contains(NotInvited, await post.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(0, runs);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    public async Task ANonMembersWriteToTheHoldingPageRouteIsRefusedByTheGate(string method)
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendAsync(
            "/not-invited",
            new HttpMethod(method),
            (AccessAuthentication.TokenHeader, app.Token(email: "stranger@example.com")));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Contains("stranger@example.com", body, StringComparison.Ordinal);
        Assert.Contains(NotInvited, body, StringComparison.Ordinal);
        Assert.DoesNotContain("owner1@example.com", body, StringComparison.Ordinal);
        Assert.DoesNotContain("helper@example.com", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMembersWriteGetsThroughTheGate()
    {
        var runs = 0;
        using var app = await AccessApp.StartAsync(web => web.MapPost("/probe", () => $"ran {++runs}"), HouseSettings);

        using var response = await app.SendAsync("/probe", HttpMethod.Post, (AccessAuthentication.TokenHeader, app.Token()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ran 1", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task ARequestWithNoTokenGetsA401AndShowsNothing()
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendAsync("/");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ANonMemberCannotReachTheHoldingPageRouteWithoutAToken()
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendAsync("/not-invited");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheHealthCheckNeedsNeitherATokenNorAMember()
    {
        using var app = await AccessApp.StartAsync(AccessApp.Settings());

        using var response = await app.SendAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("owner1@example.com", HttpStatusCode.OK, "Signed in as owner1@example.com")]
    [InlineData("stranger@example.com", HttpStatusCode.Forbidden, "stranger@example.com")]
    public async Task BothPagesWorkOnAPhone(string email, HttpStatusCode status, string text)
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendWithTokenAsync("/", app.Token(email: email));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(status, response.StatusCode);
        Assert.Contains(text, body, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">", body, StringComparison.Ordinal);
        Assert.Matches(Rule("body", "font-size: 1rem"), body);
        Assert.Matches(@"<a class=""signout"" href=""/cdn-cgi/access/logout"">", body);
        Assert.Matches(Rule(@"\.signout", "min-height: 44px"), body);
    }

    private static string Rule(string selector, string declaration) => $@"{selector}\s*\{{[^}}]*{declaration}";

    [Fact]
    public async Task AMembersUnknownPathIsStillA404WithoutTheHoldingPage()
    {
        using var app = await AccessApp.StartAsync(HouseSettings);

        using var response = await app.SendWithTokenAsync("/nope", app.Token());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(NotInvited, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task TheHoldingPageBranchAddsNoEndpointsOfItsOwn()
    {
        using var app = await AccessApp.StartAsync(web => web.MapGet("/probe", () => "ran"), HouseSettings);

        using var response = await app.SendWithTokenAsync("/", app.Token(email: "stranger@example.com"));
        var (served, registered) = app.EndpointRoutes();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        foreach (var routes in new[] { served, registered })
        {
            Assert.Single(routes, route => route is { Length: 0 });
            Assert.Single(routes, route => route == "not-invited");
            Assert.Single(routes, route => route == "/probe");
            Assert.Equal(routes.Count, routes.Distinct().Count());
        }
    }

    [Theory]
    [InlineData("/not-invited-x")]
    [InlineData("/not-invited/anything")]
    public async Task PathsBesideTheHoldingPageRouteAreGatedLikeAnyOther(string path)
    {
        var runs = 0;
        using var app = await AccessApp.StartAsync(
            web =>
            {
                web.MapGet("/not-invited-x", () => $"ran {++runs}");
                web.MapGet("/not-invited/anything", () => $"ran {++runs}");
            },
            HouseSettings);

        using var stranger = await app.SendWithTokenAsync(path, app.Token(email: "stranger@example.com"));
        var refusedRuns = runs;
        using var member = await app.SendWithTokenAsync(path, app.Token());

        Assert.Equal(HttpStatusCode.Forbidden, stranger.StatusCode);
        Assert.Null(stranger.Headers.Location);
        Assert.Contains(NotInvited, await stranger.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(0, refusedRuns);
        Assert.Equal(HttpStatusCode.OK, member.StatusCode);
        Assert.Equal("ran 1", await member.Content.ReadAsStringAsync());
    }
}
