using HouseTodoList.TestIssuer;

namespace HouseTodoList.LocalIssuer;

/// <summary>The local stub issuer: it publishes the test key set and holds the signing service, and has a page to choose the signed-in email.</summary>
internal static class LocalIssuerApp
{
    internal const string KeysPath = "/cdn-cgi/access/certs";
    internal const string IssuerKey = "Authentication:Issuer";
    internal const string AudienceKey = "Authentication:Audience";
    internal const string DefaultIssuer = "https://stub-issuer.localhost";
    internal const string DefaultAudience = "house-todo-list-local";
    private const string LoopbackAddress = "127.0.0.1";
    private const string DefaultPort = "5100";
    internal const string DefaultUrl = $"http://{LoopbackAddress}:{DefaultPort}";

    public static Task Main(string[] args) => BuildApp(args).RunAsync();

    /// <summary>Registers the services and builds the app. Tests may pass <paramref name="configureServices"/> to replace the clock.</summary>
    internal static WebApplication BuildApp(string[] args, Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration["urls"] ??= DefaultUrl;
        builder.Services.AddSingleton<StubIssuer>();
        builder.Services.AddSingleton(services => new TokenSigner(
            services.GetRequiredService<StubIssuer>(),
            builder.Configuration[IssuerKey] ?? DefaultIssuer,
            builder.Configuration[AudienceKey] ?? DefaultAudience,
            services.GetService<TimeProvider>() ?? TimeProvider.System));
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        app.MapGet(KeysPath, (StubIssuer issuer) => Results.Content(issuer.KeySetJson, "application/json"));
        SignInPages.Map(app);
        return app;
    }
}
