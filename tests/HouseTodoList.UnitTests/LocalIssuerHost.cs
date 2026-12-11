using HouseTodoList.LocalIssuer;
using Microsoft.AspNetCore.Builder;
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

    private LocalIssuerHost(WebApplication app)
    {
        this.app = app;
        client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
    }

    internal string Address => app.Urls.Single();

    internal TokenSigner Signer => app.Services.GetRequiredService<TokenSigner>();

    internal static async Task<LocalIssuerHost> StartAsync(params string[] settings)
    {
        var app = LocalIssuerApp.BuildApp(["--urls", "http://127.0.0.1:0", .. settings], services => services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now)));
        await app.StartAsync().ConfigureAwait(false);
        return new LocalIssuerHost(app);
    }

    internal Task<HttpResponseMessage> GetAsync(string path) => client.GetAsync(new Uri(path, UriKind.Relative));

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
        ((IDisposable)app).Dispose();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
