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
    public async Task ATokenThatFailsAnyCheckIsRefused()
    {
        using var app = await AccessApp.StartAsync();
        using var other = new StubIssuer();
        string[] tokens =
        [
            app.Token(signer: other),
            app.Token(issuer: "https://other.example.test"),
            app.Token(audience: "another-access-application"),
            app.Token(lifetime: TimeSpan.FromHours(-1)),
            app.Token(email: null),
        ];

        foreach (var token in tokens)
        {
            using var response = await app.SendWithTokenAsync("/nope", token);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("Cf-Access-Authenticated-User-Email", "owner1@example.com")]
    [InlineData("Cookie", "CF_Authorization={token}")]
    [InlineData("Authorization", "Bearer {token}")]
    public async Task ATokenOrEmailInAnyOtherPlaceIsIgnored(string header, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        using var app = await AccessApp.StartAsync();

        using var response = await app.SendAsync("/nope", null, (header, value.Replace("{token}", app.Token(), StringComparison.Ordinal)));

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
    public async Task TheHealthCheckAnswersEvenWithABadToken()
    {
        using var app = await AccessApp.StartAsync();
        using var other = new StubIssuer();

        using var expired = await app.SendWithTokenAsync(Program.HealthPath, app.Token(lifetime: TimeSpan.FromHours(-1)));
        using var wrongKey = await app.SendWithTokenAsync(Program.HealthPath, app.Token(signer: other));

        Assert.Equal(HttpStatusCode.OK, expired.StatusCode);
        Assert.Equal(HttpStatusCode.OK, wrongKey.StatusCode);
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
}
