using HouseTodoList.TestIssuer;
using Yarp.ReverseProxy.Forwarder;

namespace HouseTodoList.LocalIssuer;

/// <summary>The local stub issuer: it publishes the test key set and holds the signing service, and has a page to choose the signed-in email.</summary>
internal static class LocalIssuerApp
{
    internal const string KeysPath = "/cdn-cgi/access/certs";
    internal const string IssuerKey = "Authentication:Issuer";
    internal const string AudienceKey = "Authentication:Audience";
    internal const string DefaultIssuer = "https://stub-issuer.localhost";
    internal const string DefaultAudience = "house-todo-list-local";
    internal const string AppUrlKey = "AppUrl";
    private const string LoopbackAddress = "127.0.0.1";
    private const string LocalhostName = "localhost";
    internal const string DefaultAppUrl = $"http://{LoopbackAddress}:5200";

    /// <summary>Where the browser reaches the stub, over plain HTTP.</summary>
    internal const string DefaultHttpUrl = $"http://{LoopbackAddress}:5100";

    /// <summary>Where the app fetches the keys: the app's key fetch requires HTTPS, so this uses the development certificate.</summary>
    internal const string DefaultHttpsUrl = $"https://{LocalhostName}:5101";

    public static Task Main(string[] args) => BuildApp(args).RunAsync();

    /// <summary>Registers the services and builds the app. Tests may pass <paramref name="configureServices"/> to replace the clock.</summary>
    internal static WebApplication BuildApp(string[] args, Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration["urls"] ??= $"{DefaultHttpUrl};{DefaultHttpsUrl}";
        builder.Services.AddSingleton<StubIssuer>();
        builder.Services.AddSingleton(services => new TokenSigner(
            services.GetRequiredService<StubIssuer>(),
            builder.Configuration[IssuerKey] ?? DefaultIssuer,
            builder.Configuration[AudienceKey] ?? DefaultAudience,
            services.GetService<TimeProvider>() ?? TimeProvider.System));
        builder.Services.AddHttpForwarder();
        builder.Services.AddSingleton(services => new AppForwarder(
            services.GetRequiredService<IHttpForwarder>(),
            services.GetRequiredService<TokenSigner>(),
            builder.Configuration[AppUrlKey] ?? DefaultAppUrl));
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        app.MapGet(KeysPath, (StubIssuer issuer) => Results.Content(issuer.KeySetJson, "application/json"));
        SignInPages.Map(app);
        app.Map("/{**path}", async (HttpContext context, AppForwarder forwarder) =>
        {
            return EmailCookie.Read(context.Request) is { } email
                ? await forwarder.ForwardAsync(context, email).ConfigureAwait(false)
                : SignInPages.Picker();
        });
        return app;
    }
}
