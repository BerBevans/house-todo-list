using System.Security.Cryptography.X509Certificates;
using HouseTodoList.LocalIssuer;
using HouseTodoList.TestIssuer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HouseTodoList.UnitTests;

/// <summary>The local stub issuer running in-process on a loopback port the system picks, with a clock the test controls.</summary>
internal sealed class LocalIssuerHost : IDisposable
{
    internal static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private readonly WebApplication app;
    private readonly HttpClient client;
    private readonly HttpClientHandler clientHandler;
    private readonly HttpClientHandler plainHandler;
    private readonly HttpClient plainClient;

    private LocalIssuerHost(WebApplication app, TestClock clock, X509Certificate2? trusted = null)
    {
        this.app = app;
        Clock = clock;
        clientHandler = new HttpClientHandler { CheckCertificateRevocationList = true };
        plainHandler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, CheckCertificateRevocationList = true };
        if (trusted is not null)
        {
            var trustedThumbprint = trusted.Thumbprint;
            clientHandler.ServerCertificateCustomValidationCallback = (_, certificate, _, _) => HasThumbprint(certificate, trustedThumbprint);
            plainHandler.ServerCertificateCustomValidationCallback = (_, certificate, _, _) => HasThumbprint(certificate, trustedThumbprint);
        }

        client = new HttpClient(clientHandler, disposeHandler: false) { BaseAddress = new Uri(app.Urls.Single()) };
        plainClient = new HttpClient(plainHandler, disposeHandler: false) { BaseAddress = client.BaseAddress };
    }

    internal string Address => app.Urls.Single();

    internal TestClock Clock { get; }

    internal string KeySetJson => app.Services.GetRequiredService<StubIssuer>().KeySetJson;

    internal TokenSigner Signer => app.Services.GetRequiredService<TokenSigner>();

    /// <summary>Tells the stub where the app is. It reads this when it first forwards a request, so call it before then.</summary>
    internal void ForwardTo(string appUrl) => app.Configuration[LocalIssuerApp.AppUrlKey] = appUrl;

    internal static async Task<LocalIssuerHost> StartAsync(params string[] settings)
    {
        var clock = new TestClock(Now);
        var app = LocalIssuerApp.BuildApp(["--urls", "http://127.0.0.1:0", .. settings], services => services.AddSingleton<TimeProvider>(clock));
        await app.StartAsync().ConfigureAwait(false);
        return new LocalIssuerHost(app, clock);
    }

    /// <summary>
    /// Starts the stub on the given HTTPS address, serving <paramref name="certificate"/>. Both its clients accept a
    /// server certificate only when its thumbprint equals that of <paramref name="trusted"/>, which is
    /// <paramref name="certificate"/> unless given.
    /// </summary>
    internal static async Task<LocalIssuerHost> StartHttpsAsync(string url, X509Certificate2 certificate, X509Certificate2? trusted = null)
    {
        var clock = new TestClock(Now);
        var app = LocalIssuerApp.BuildApp(["--urls", url], services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.Configure<KestrelServerOptions>(options => options.ConfigureHttpsDefaults(https => https.ServerCertificate = certificate));
        });
        await app.StartAsync().ConfigureAwait(false);
        return new LocalIssuerHost(app, clock, trusted ?? certificate);
    }

    private static bool HasThumbprint(X509Certificate2? presented, string thumbprint) =>
        presented is not null && string.Equals(presented.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase);

    internal Task<HttpResponseMessage> GetAsync(string path) => client.GetAsync(new Uri(path, UriKind.Relative));

    /// <summary>Sends a GET that carries the given raw <c>Cookie</c> header, without following redirects or keeping cookies.</summary>
    internal async Task<HttpResponseMessage> GetAsync(string path, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        return await plainClient.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>Sends the request without following redirects or keeping cookies; its path is relative to the stub.</summary>
    internal Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => plainClient.SendAsync(request);

    /// <summary>Posts the content as is, without following redirects or keeping cookies; <paramref name="cookie"/> is a raw <c>Cookie</c> header.</summary>
    internal async Task<HttpResponseMessage> PostAsync(string path, HttpContent content, string? cookie = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = content };
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await plainClient.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>Posts a form holding the raw, already encoded <c>email</c> field.</summary>
    internal Task<HttpResponseMessage> PostEmailAsync(string encodedEmail, string? cookie = null) =>
        PostAsync("/sign-in", new StringContent($"email={encodedEmail}", System.Text.Encoding.UTF8, "application/x-www-form-urlencoded"), cookie);

    /// <summary>The signing keys as read from the served key set.</summary>
    internal async Task<IReadOnlyList<SecurityKey>> PublishedKeysAsync()
    {
        var json = await client.GetStringAsync(new Uri(LocalIssuerApp.KeysPath, UriKind.Relative)).ConfigureAwait(false);
        return new JsonWebKeySet(json).GetSigningKeys().ToList();
    }

    internal static Task<TokenValidationResult> ValidateAsync(string token, IEnumerable<SecurityKey> keys, DateTimeOffset at, string issuer, string audience) =>
        new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKeys = keys,
            ClockSkew = TimeSpan.Zero,
            LifetimeValidator = (notBefore, expires, _, _) => notBefore <= at.UtcDateTime && at.UtcDateTime < expires,
        });

    public void Dispose()
    {
        client.Dispose();
        plainClient.Dispose();
        clientHandler.Dispose();
        plainHandler.Dispose();
        ((IDisposable)app).Dispose();
    }

    internal sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now;

        internal TestClock(DateTimeOffset now) => this.now = now;

        public override DateTimeOffset GetUtcNow() => now;

        internal void Advance(TimeSpan by) => now += by;
    }
}
