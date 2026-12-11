using System.Net;
using System.Text;
using HouseTodoList.LocalIssuer;
using Microsoft.AspNetCore.Http;

namespace HouseTodoList.UnitTests;

public sealed class LocalIssuerSignInTests
{
    private const string SetCookieHeader = "Set-Cookie";

    [Theory]
    [InlineData("/")]
    [InlineData("/switch")]
    public async Task TheSignInFormShowsWhenNobodyIsSignedInAndOnSwitch(string path)
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        AssertHasForm(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SwitchOffersTheFormToSomeoneSignedIn()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync("/switch", "stub-email=owner1%40example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertHasForm(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ChoosingAnEmailRedirectsHomeAndSetsASessionCookie()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.PostEmailAsync("owner1%40example.com");

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        var cookie = Assert.Single(response.Headers.GetValues(SetCookieHeader)).ToUpperInvariant();
        Assert.StartsWith("STUB-EMAIL=OWNER1%40EXAMPLE.COM", cookie, StringComparison.Ordinal);
        Assert.Contains("HTTPONLY", cookie, StringComparison.Ordinal);
        Assert.Contains("SAMESITE=LAX", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("SECURE", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("EXPIRES", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("MAX-AGE", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePageNamesTheSignedInEmailAndLinksToSwitch()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync("/", "stub-email=owner1%40example.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Signed in as owner1@example.com", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/switch\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<form", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEmailIsTrimmedButItsCaseIsKept()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.PostEmailAsync("%20Owner1@Example.com%20");

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.StartsWith("stub-email=Owner1%40Example.com;", Assert.Single(response.Headers.GetValues(SetCookieHeader)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("%20%20")]
    [InlineData("owner1")]
    [InlineData("%40example.com")]
    [InlineData("owner1%40")]
    [InlineData("a%40%40example.com")]
    [InlineData("a%20b%40example.com")]
    [InlineData("Owner%20%3Cowner1%40example.com%3E")]
    public async Task AnInvalidEmailIsRefusedWithTheFormAgainAndNoCookie(string encodedEmail)
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.PostEmailAsync(encodedEmail);

        await AssertRefusedWithFormAsync(response);
    }

    [Fact]
    public async Task AFormWithNoEmailFieldIsRefusedWithTheFormAgainAndNoCookie()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.PostAsync("/sign-in", new StringContent("other=x", Encoding.UTF8, "application/x-www-form-urlencoded"));

        await AssertRefusedWithFormAsync(response);
    }

    [Fact]
    public async Task APostThatIsNotAFormIsABadRequestWithNoCookie()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.PostAsync("/sign-in", new StringContent("{\"email\":\"owner1@example.com\"}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains(SetCookieHeader));
    }

    [Fact]
    public async Task AJsonBodyLabelledMultipartWithNoBoundaryIsABadRequestWithNoCookie()
    {
        using var host = await LocalIssuerHost.StartAsync();
        using var content = new StringContent("{\"email\":\"owner1@example.com\"}", Encoding.UTF8);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("multipart/form-data");

        using var response = await host.PostAsync("/sign-in", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains(SetCookieHeader));
    }

    [Fact]
    public async Task SwitchingReplacesTheChosenEmail()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.PostEmailAsync("helper%40example.com", "stub-email=owner1%40example.com");
        var cookie = Assert.Single(response.Headers.GetValues(SetCookieHeader)).Split(';')[0];
        using var page = await host.GetAsync("/", cookie);

        Assert.Equal("stub-email=helper%40example.com", cookie);
        Assert.Contains("Signed in as helper@example.com", await page.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEmailIsShownHtmlEncoded()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync("/", "stub-email=a%26b%40example.com");

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Signed in as a&amp;b@example.com", html, StringComparison.Ordinal);
        Assert.DoesNotContain("a&b@", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABadCookieCountsAsSignedOut()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync("/", "stub-email=owner1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertHasForm(await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("stub-email=owner1%40example.com", "owner1@example.com")]
    [InlineData("stub-email=Owner1%40Example.com", "Owner1@Example.com")]
    [InlineData("other=1", null)]
    [InlineData("stub-email=", null)]
    [InlineData("stub-email=owner1", null)]
    [InlineData("stub-email=%ZZ", null)]
    public void TheCookieReaderGivesTheChosenEmailOrNull(string cookieHeader, string? expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = cookieHeader;

        Assert.Equal(expected, EmailCookie.Read(context.Request));
    }

    [Fact]
    public void TheCookieReaderGivesNullWhenThereIsNoCookie()
    {
        Assert.Null(EmailCookie.Read(new DefaultHttpContext().Request));
    }

    [Fact]
    public async Task TheSignInPagesAndRedirectCarryNoToken()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var form = await host.GetAsync("/");
        using var signedIn = await host.GetAsync("/", "stub-email=owner1%40example.com");
        using var redirect = await host.PostEmailAsync("owner1%40example.com");

        foreach (var response in new[] { form, signedIn, redirect })
        {
            Assert.DoesNotContain("eyJ", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.DoesNotContain("eyJ", string.Concat(response.Headers.SelectMany(h => h.Value)), StringComparison.Ordinal);
        }
    }

    private static void AssertHasForm(string html)
    {
        Assert.Contains("<form method=\"post\" action=\"/sign-in\">", html, StringComparison.Ordinal);
        Assert.Contains("<input type=\"text\" name=\"email\">", html, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">", html, StringComparison.Ordinal);
    }

    private static async Task AssertRefusedWithFormAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        AssertHasForm(html);
        Assert.Contains("is not valid", html, StringComparison.Ordinal);
        Assert.False(response.Headers.Contains(SetCookieHeader));
    }
}
