using System.Net;
using HouseTodoList.TestIssuer;
using HouseTodoList.Web;

namespace HouseTodoList.UnitTests;

public sealed class AccessAuthenticationTests
{
    [Fact]
    public async Task AValidTokenGetsPastAuthentication()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendWithTokenAsync("/nope", app.Token());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TheKeysAreFetchedFromTheConfiguredKeysUrl()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendWithTokenAsync("/nope", app.Token());

        Assert.Equal(new Uri(AccessApp.KeysUrl), Assert.Single(app.KeyRequests));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/nope")]
    public async Task ARequestWithNoTokenIsRefusedWithNothingInTheBody(string path)
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ATokenSignedWithADifferentKeyIsRefused()
    {
        using var app = await AccessApp.StartAsync();
        using var other = new StubIssuer();

        await AssertRefused(app, app.Token(signer: other));
    }

    [Fact]
    public async Task ATokenFromAnotherIssuerIsRefused()
    {
        using var app = await AccessApp.StartAsync();

        await AssertRefused(app, app.Token(issuer: "https://other.example.test"));
    }

    [Fact]
    public async Task ATokenForAnotherAudienceIsRefused()
    {
        using var app = await AccessApp.StartAsync();

        await AssertRefused(app, app.Token(audience: "another-access-application"));
    }

    [Fact]
    public async Task AnExpiredTokenIsRefused()
    {
        using var app = await AccessApp.StartAsync();

        await AssertRefused(app, app.Token(lifetime: TimeSpan.FromHours(-1)));
    }

    [Fact]
    public async Task ATokenWithNoEmailIsRefused()
    {
        using var app = await AccessApp.StartAsync();

        await AssertRefused(app, app.Token(email: null));
    }

    [Fact]
    public async Task ThePlainEmailHeaderIsIgnored()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync("/nope", null, ("Cf-Access-Authenticated-User-Email", "owner1@example.com"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheAccessCookieIsIgnored()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync("/nope", null, ("Cookie", $"CF_Authorization={app.Token()}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ATokenInTheAuthorizationHeaderIsIgnored()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync("/nope", null, ("Authorization", $"Bearer {app.Token()}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheHealthCheckNeedsNoToken()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync(Program.HealthPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("GET", "/healthz/anything")]
    [InlineData("GET", "/nope")]
    [InlineData("POST", "/nope")]
    public async Task OnlyTheHealthCheckIsExemptFromAuthentication(string method, string path)
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync(path, new HttpMethod(method));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheHealthCheckAnswersEvenWithAnExpiredToken()
    {
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendWithTokenAsync(Program.HealthPath, app.Token(lifetime: TimeSpan.FromHours(-1)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task TheHealthCheckAnswersEvenWithAWronglySignedToken()
    {
        using var app = await AccessApp.StartAsync();
        using var other = new StubIssuer();

        using var response = await app.SendWithTokenAsync(Program.HealthPath, app.Token(signer: other));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnlyTokensForTheConfiguredValuesAreAccepted()
    {
        using var app = await AccessApp.StartAsync(AccessApp.Settings(issuer: "https://other.example.test", audience: "another-access-application"));

        using var oldValues = await app.SendWithTokenAsync("/nope", app.Token());
        using var newValues = await app.SendWithTokenAsync("/nope", app.Token(issuer: "https://other.example.test", audience: "another-access-application"));

        Assert.Equal(HttpStatusCode.Unauthorized, oldValues.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, newValues.StatusCode);
    }

    [Theory]
    [InlineData(AccessAuthentication.IssuerKey)]
    [InlineData(AccessAuthentication.KeysUrlKey)]
    [InlineData(AccessAuthentication.AudienceKey)]
    public void AMissingSettingStopsTheAppStartingAndNamesTheKey(string missing)
    {
        string[] args = ["--environment", "Testing", $"--Storage:DatabasePath={Path.Combine(Path.GetTempPath(), "never-created.db")}", .. AccessApp.Settings().Where(s => !s.StartsWith($"--{missing}=", StringComparison.Ordinal))];

        var error = Assert.Throws<InvalidOperationException>(() => Program.BuildApp(args));

        Assert.Contains(missing, error.Message, StringComparison.Ordinal);
    }

    private static async Task AssertRefused(AccessApp app, string token)
    {
        using var response = await app.SendWithTokenAsync("/nope", token).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
