using System.Net;
using System.Security.Authentication;
using System.Text.Json;
using HouseTodoList.LocalIssuer;
using Microsoft.AspNetCore.Builder;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HouseTodoList.UnitTests;

public sealed class LocalIssuerTests
{
    private const string DefaultIssuer = LocalIssuerApp.DefaultIssuer;
    private const string DefaultAudience = LocalIssuerApp.DefaultAudience;

    [Fact]
    public async Task TheKeySetHasOneSigningKeyAndNoPrivateParameters()
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync(LocalIssuerApp.KeysPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var key = Assert.Single(document.RootElement.GetProperty("keys").EnumerateArray());
        Assert.Equal("RSA", key.GetProperty("kty").GetString());
        Assert.Equal("test-key", key.GetProperty("kid").GetString());
        var names = key.EnumerateObject().Select(p => p.Name).ToList();
        Assert.DoesNotContain("d", names);
        Assert.DoesNotContain("p", names);
        Assert.DoesNotContain("q", names);
    }

    [Fact]
    public async Task ATokenValidatesAgainstTheKeyTheStubPublishes()
    {
        using var host = await LocalIssuerHost.StartAsync();
        var token = host.Signer.Sign("owner1@example.com");

        var result = await LocalIssuerHost.ValidateAsync(token, await host.PublishedKeysAsync(), LocalIssuerHost.Now, DefaultIssuer, DefaultAudience);

        Assert.True(result.IsValid);
        Assert.Equal("owner1@example.com", ((JsonWebToken)result.SecurityToken).GetClaim("email").Value);
    }

    [Fact]
    public async Task ATokenFromOneStubFailsOnTheSignatureAgainstAnotherStubsKeys()
    {
        using var first = await LocalIssuerHost.StartAsync();
        using var second = await LocalIssuerHost.StartAsync();
        var token = first.Signer.Sign("owner1@example.com");

        var result = await LocalIssuerHost.ValidateAsync(token, await second.PublishedKeysAsync(), LocalIssuerHost.Now, DefaultIssuer, DefaultAudience);

        Assert.False(result.IsValid);
        Assert.IsType<Microsoft.IdentityModel.Tokens.SecurityTokenInvalidSignatureException>(result.Exception);
    }

    [Fact]
    public async Task ATokenStartsWhenItIsIssuedAndExpiresFiveMinutesLater()
    {
        using var host = await LocalIssuerHost.StartAsync();
        var token = host.Signer.Sign("owner1@example.com");
        var keys = await host.PublishedKeysAsync();

        var parsed = new JsonWebToken(token);
        var beforeExpiry = await LocalIssuerHost.ValidateAsync(token, keys, LocalIssuerHost.Now.AddMinutes(4).AddSeconds(59), DefaultIssuer, DefaultAudience);
        var atExpiry = await LocalIssuerHost.ValidateAsync(token, keys, LocalIssuerHost.Now.AddMinutes(5), DefaultIssuer, DefaultAudience);

        Assert.Equal(LocalIssuerHost.Now, new DateTimeOffset(parsed.ValidFrom));
        Assert.Equal(LocalIssuerHost.Now.AddMinutes(5), new DateTimeOffset(parsed.ValidTo));
        Assert.True(beforeExpiry.IsValid);
        Assert.False(atExpiry.IsValid);
        Assert.IsType<Microsoft.IdentityModel.Tokens.SecurityTokenInvalidLifetimeException>(atExpiry.Exception);
    }

    [Fact]
    public async Task TheSigningServiceNeedsNoRequestToTheStub()
    {
        using var host = await LocalIssuerHost.StartAsync();

        var token = host.Signer.Sign("helper@example.com");

        Assert.Equal("helper@example.com", new JsonWebToken(token).GetClaim("email").Value);
    }

    [Fact]
    public async Task TheIssuerAndAudienceComeFromConfiguration()
    {
        using var host = await LocalIssuerHost.StartAsync("--Authentication:Issuer=https://other.example.test", "--Authentication:Audience=other-audience");

        var token = new JsonWebToken(host.Signer.Sign("owner1@example.com"));

        Assert.Equal("https://other.example.test", token.Issuer);
        Assert.Equal("other-audience", Assert.Single(token.Audiences));
    }

    [Fact]
    public async Task TheIssuerAndAudienceDefaultToLocalOnlyValues()
    {
        using var host = await LocalIssuerHost.StartAsync();

        var token = new JsonWebToken(host.Signer.Sign("owner1@example.com"));

        Assert.Equal("https://stub-issuer.localhost", token.Issuer);
        Assert.Equal("house-todo-list-local", Assert.Single(token.Audiences));
    }

    [Theory]
    [InlineData("/lists")]
    [InlineData("/token")]
    [InlineData("/favicon.ico")]
    [InlineData("/switch/extra")]
    [InlineData("/cdn-cgi/access/certs/extra")]
    public async Task EveryOtherPathAnswersThePickerAndGivesNoTokenWhenNobodyIsSignedIn(string path)
    {
        using var host = await LocalIssuerHost.StartAsync();

        using var response = await host.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<form", body, StringComparison.Ordinal);
        Assert.DoesNotContain("eyJ", body, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStubListensOnLoopbackPort5100ForTheBrowserAndLocalhostPort5101ForTheKeysByDefault()
    {
        using var app = LocalIssuerApp.BuildApp([]);

        Assert.Equal("http://127.0.0.1:5100", LocalIssuerApp.DefaultHttpUrl);
        Assert.Equal("https://localhost:5101", LocalIssuerApp.DefaultHttpsUrl);
        Assert.Equal("http://127.0.0.1:5100;https://localhost:5101", app.Configuration["urls"]);
    }

    [Fact]
    public async Task TheStubServesTheSameKeySetOverHttpsWithTheCertificateItIsGiven()
    {
        using var certificate = TestCertificate.Create();
        using var host = await LocalIssuerHost.StartHttpsAsync("https://127.0.0.1:0", certificate);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(LocalIssuerApp.KeysPath, UriKind.Relative));

        using var response = await host.SendAsync(request);

        Assert.StartsWith("https://", host.Address, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(host.KeySetJson, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TheDefaultClientOfTheHttpsHostTrustsTheTestCertificate()
    {
        using var certificate = TestCertificate.Create();
        using var host = await LocalIssuerHost.StartHttpsAsync("https://127.0.0.1:0", certificate);

        using var response = await host.GetAsync(LocalIssuerApp.KeysPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task TheClientsOfTheHttpsHostRefuseACertificateThatIsNotTheTestCertificate()
    {
        using var served = TestCertificate.Create();
        using var trusted = TestCertificate.Create();
        using var host = await LocalIssuerHost.StartHttpsAsync("https://127.0.0.1:0", served, trusted);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(LocalIssuerApp.KeysPath, UriKind.Relative));

        var plain = await Assert.ThrowsAsync<HttpRequestException>(() => host.GetAsync(LocalIssuerApp.KeysPath));
        var sent = await Assert.ThrowsAsync<HttpRequestException>(() => host.SendAsync(request));

        Assert.IsType<AuthenticationException>(plain.InnerException);
        Assert.IsType<AuthenticationException>(sent.InnerException);
    }

    [Fact]
    public async Task TheStubListensOnTheGivenHttpAddressAloneWithoutACertificate()
    {
        using var host = await LocalIssuerHost.StartAsync();

        Assert.StartsWith("http://127.0.0.1:", host.Address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheUrlSettingOverridesTheDefaultAddress()
    {
        using var host = await LocalIssuerHost.StartAsync();

        var address = new Uri(host.Address);

        Assert.Equal("127.0.0.1", address.Host);
        Assert.NotEqual(5100, address.Port);
        Assert.NotEqual(0, address.Port);
    }
}
