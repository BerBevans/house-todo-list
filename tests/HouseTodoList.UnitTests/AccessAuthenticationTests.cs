using System.Net;
using HouseTodoList.TestIssuer;
using HouseTodoList.Web;

namespace HouseTodoList.UnitTests;

public sealed class AccessAuthenticationTests
{
    [Fact]
    public async Task AValidTokenGetsPastAuthentication()
    {
        using var app = await AccessApp.StartAsync([.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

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

    [Theory]
    [InlineData("signed with another key")]
    [InlineData("from another issuer")]
    [InlineData("for another audience")]
    [InlineData("expired")]
    [InlineData("with no email")]
    [InlineData("not valid yet")]
    [InlineData("with no start")]
    [InlineData("with no expiry")]
    public async Task ATokenThatFailsAnyCheckIsRefused(string failure)
    {
        using var app = await AccessApp.StartAsync();
        using var other = new StubIssuer();
        var token = failure switch
        {
            "signed with another key" => app.Token(signer: other),
            "from another issuer" => app.Token(issuer: "https://other.example.test"),
            "for another audience" => app.Token(audience: "another-access-application"),
            "expired" => app.Token(lifetime: TimeSpan.FromHours(-1)),
            "with no email" => app.Token(email: null),
            "not valid yet" => app.Token(startsIn: TimeSpan.FromMinutes(30)),
            "with no start" => app.Token(hasStart: false),
            "with no expiry" => app.Token(hasExpiry: false),
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Not a known bad token."),
        };

        using var response = await app.SendWithTokenAsync("/nope", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
        using var app = await AccessApp.StartAsync([.. AccessApp.Settings(issuer: "https://other.example.test", audience: "another-access-application"), .. AccessApp.OwnerSettings]);

        using var oldValues = await app.SendWithTokenAsync("/nope", app.Token());
        using var newValues = await app.SendWithTokenAsync("/nope", app.Token(issuer: "https://other.example.test", audience: "another-access-application"));

        Assert.Equal(HttpStatusCode.Unauthorized, oldValues.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, newValues.StatusCode);
    }

    [Theory]
    [InlineData(AccessAuthentication.IssuerKey, false)]
    [InlineData(AccessAuthentication.KeysUrlKey, false)]
    [InlineData(AccessAuthentication.AudienceKey, false)]
    [InlineData(AccessAuthentication.IssuerKey, true)]
    [InlineData(AccessAuthentication.KeysUrlKey, true)]
    [InlineData(AccessAuthentication.AudienceKey, true)]
    public void AMissingOrEmptySettingStopsTheAppStartingAndNamesTheKey(string missing, bool presentButEmpty)
    {
        string[] args =
        [
            "--environment",
            "Testing",
            $"--Storage:DatabasePath={Path.Combine(Path.GetTempPath(), "never-created.db")}",
            .. AccessApp.Settings().Where(s => !s.StartsWith($"--{missing}=", StringComparison.Ordinal)),
            .. presentButEmpty ? [$"--{missing}="] : Array.Empty<string>(),
        ];

        var error = Assert.Throws<InvalidOperationException>(() => Program.BuildApp(args));

        Assert.Contains(missing, error.Message, StringComparison.Ordinal);
    }
}
