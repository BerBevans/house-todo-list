using System.Net;
using System.Text;
using HouseTodoList.LocalIssuer;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HouseTodoList.UnitTests;

public sealed class LocalIssuerForwardingTests
{
    private const string SignedIn = "stub-email=owner1%40example.com";
    private const string TokenHeader = "Cf-Access-Jwt-Assertion";

    [Theory]
    [InlineData("/lists?x=1")]
    [InlineData("/favicon.ico")]
    [InlineData("/")]
    public async Task ASignedInRequestReachesTheAppUnchangedWithATokenForTheChosenEmail(string path)
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var response = await SendAsync(host, HttpMethod.Get, path);

        var received = Assert.Single(app.Received);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("GET", received.Method);
        Assert.Equal(path, received.PathAndQuery);
        Assert.Equal(new Uri(host.Address).Authority, received.Host);
        Assert.Equal("owner1@example.com", await ValidEmailAsync(host, Assert.Single(received.Header(TokenHeader))!, LocalIssuerHost.Now));
    }

    [Fact]
    public async Task EachForwardedRequestGetsItsOwnTokenThatLastsFiveMinutes()
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var first = await SendAsync(host, HttpMethod.Get, "/lists");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        using var second = await SendAsync(host, HttpMethod.Get, "/lists");

        var tokens = app.Received.Select(r => new JsonWebToken(Assert.Single(r.Header(TokenHeader)))).ToList();
        Assert.NotEqual(tokens[0].EncodedToken, tokens[1].EncodedToken);
        Assert.Equal(LocalIssuerHost.Now, new DateTimeOffset(tokens[0].ValidFrom));
        Assert.Equal(LocalIssuerHost.Now.AddMinutes(1), new DateTimeOffset(tokens[1].ValidFrom));
        Assert.Equal(LocalIssuerHost.Now.AddMinutes(5), new DateTimeOffset(tokens[0].ValidTo));
        Assert.Equal(LocalIssuerHost.Now.AddMinutes(6), new DateTimeOffset(tokens[1].ValidTo));
    }

    [Theory]
    [InlineData("GET", "/switch")]
    [InlineData("GET", LocalIssuerApp.KeysPath)]
    [InlineData("POST", "/sign-in")]
    public async Task TheStubAnswersItsOwnPathsItselfEvenWhenSignedIn(string method, string path)
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var response = await SendAsync(host, new HttpMethod(method), path);

        Assert.Empty(app.Received);
        Assert.DoesNotContain("from the app", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMethodTheBodyAndOtherHeadersAreForwarded()
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var request = Request(HttpMethod.Post, "/lists");
        request.Content = new StringContent("name=milk", Encoding.UTF8, "application/x-www-form-urlencoded");
        request.Headers.Add("X-Test", "1");
        using var response = await host.SendAsync(request);

        var received = Assert.Single(app.Received);
        Assert.Equal("POST", received.Method);
        Assert.Equal("name=milk", received.Body);
        Assert.Equal("1", Assert.Single(received.Header("X-Test")));
    }

    [Theory]
    [InlineData("stub-email=owner1%40example.com; theme=dark", "theme=dark")]
    [InlineData("theme=dark; stub-email=owner1%40example.com", "theme=dark")]
    [InlineData("stub-email=owner1%40example.com", null)]
    public async Task TheStubsCookieIsStrippedAndOthersAreKept(string cookie, string? expected)
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var response = await SendAsync(host, HttpMethod.Get, "/lists", cookie);

        Assert.Equal(expected, Assert.Single(app.Received).Header("Cookie").SingleOrDefault());
    }

    [Theory]
    [InlineData("forged")]
    [InlineData("forged", "also forged")]
    public async Task AnIncomingTokenIsOverwrittenAndNeverPassedOn(params string[] incoming)
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var request = Request(HttpMethod.Get, "/lists");
        request.Headers.Add(TokenHeader, incoming);
        using var response = await host.SendAsync(request);

        var token = Assert.Single(Assert.Single(app.Received).Header(TokenHeader))!;
        Assert.Equal("owner1@example.com", await ValidEmailAsync(host, token, LocalIssuerHost.Now));
    }

    [Fact]
    public async Task TheAppsResponseComesBackUnchangedAndARedirectIsNotFollowed()
    {
        using var app = await FakeApp.StartAsync(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status302Found;
            context.Response.Headers.Location = "/elsewhere";
            context.Response.Headers.SetCookie = "session=abc; path=/";
            await context.Response.WriteAsync("moved").ConfigureAwait(false);
        });
        using var host = await StartAsync(app);

        using var response = await SendAsync(host, HttpMethod.Get, "/lists");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/elsewhere", response.Headers.Location?.OriginalString);
        Assert.Equal("session=abc; path=/", Assert.Single(response.Headers.GetValues("Set-Cookie")));
        Assert.Equal("moved", await response.Content.ReadAsStringAsync());
        Assert.Single(app.Received);
    }

    [Fact]
    public async Task ABadGatewayShowsNoTokenWhenTheAppIsNotRunning()
    {
        string unused;
        using (var app = await FakeApp.StartAsync())
        {
            unused = app.Address;
        }

        using var host = await LocalIssuerHost.StartAsync($"--{LocalIssuerApp.AppUrlKey}={unused}");

        using var response = await SendAsync(host, HttpMethod.Get, "/");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.DoesNotContain("eyJ", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("eyJ", string.Concat(response.Headers.SelectMany(h => h.Value)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SwitchingReplacesTheChosenEmail()
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var signIn = await host.PostEmailAsync("helper%40example.com", SignedIn);
        var cookie = Assert.Single(signIn.Headers.GetValues("Set-Cookie")).Split(';')[0];
        using var response = await SendAsync(host, HttpMethod.Get, "/lists", cookie);

        Assert.Equal(HttpStatusCode.SeeOther, signIn.StatusCode);
        Assert.Equal("/", signIn.Headers.Location?.OriginalString);
        Assert.Equal("stub-email=helper%40example.com", cookie);
        Assert.Equal("helper@example.com", await ValidEmailAsync(host, Assert.Single(Assert.Single(app.Received).Header(TokenHeader))!, LocalIssuerHost.Now));
    }

    [Theory]
    [InlineData("POST", "/")]
    [InlineData("PUT", "/")]
    [InlineData("DELETE", "/lists")]
    [InlineData("POST", "/lists")]
    [InlineData("POST", "/switch")]
    public async Task SignedOutEveryMethodAndPathAnswersThePickerAndNothingIsForwarded(string method, string path)
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var request = Request(new HttpMethod(method), path, null);
        request.Content = new StringContent("name=milk", Encoding.UTF8, "application/x-www-form-urlencoded");
        using var response = await host.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<form", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(app.Received);
    }

    [Fact]
    public void TheAppIsExpectedOnLoopbackPort5200ByDefault()
    {
        Assert.Equal("http://127.0.0.1:5200", LocalIssuerApp.DefaultAppUrl);
    }

    [Theory]
    [InlineData(null, "/")]
    [InlineData(null, "/switch")]
    [InlineData(null, "/lists")]
    [InlineData("stub-email=owner1", "/")]
    [InlineData("stub-email=owner1", "/lists")]
    [InlineData("stub-email=owner1", "/token")]
    public async Task NothingIsForwardedWhenNobodyIsSignedIn(string? cookie, string path)
    {
        using var app = await FakeApp.StartAsync();
        using var host = await StartAsync(app);

        using var response = await SendAsync(host, HttpMethod.Get, path, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(app.Received);
    }

    private static Task<LocalIssuerHost> StartAsync(FakeApp app) => LocalIssuerHost.StartAsync($"--{LocalIssuerApp.AppUrlKey}={app.Address}");

    private static HttpRequestMessage Request(HttpMethod method, string path, string? cookie = SignedIn)
    {
        var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return request;
    }

    private static async Task<HttpResponseMessage> SendAsync(LocalIssuerHost host, HttpMethod method, string path, string? cookie = SignedIn)
    {
        using var request = Request(method, path, cookie);
        return await host.SendAsync(request).ConfigureAwait(false);
    }

    private static async Task<string?> ValidEmailAsync(LocalIssuerHost host, string token, DateTimeOffset at)
    {
        var keys = await host.PublishedKeysAsync().ConfigureAwait(false);
        var result = await LocalIssuerHost.ValidateAsync(token, keys, at, LocalIssuerApp.DefaultIssuer, LocalIssuerApp.DefaultAudience).ConfigureAwait(false);

        Assert.True(result.IsValid);
        return ((JsonWebToken)result.SecurityToken).GetClaim("email").Value;
    }
}
