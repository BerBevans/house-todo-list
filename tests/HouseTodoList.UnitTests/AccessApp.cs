using System.Net;
using System.Reflection;
using HouseTodoList.Adapters;
using HouseTodoList.TestIssuer;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HouseTodoList.UnitTests;

/// <summary>
/// The real app on a loopback address, configured to trust a <see cref="StubIssuer"/> whose keys are
/// served through the same HttpClient code path as Cloudflare's, and with a clock the test controls.
/// </summary>
internal sealed class AccessApp : IDisposable
{
    internal const string Issuer = "https://team.example.test";
    internal const string Audience = "the-access-application";
    internal const string KeysUrl = "https://team.example.test/cdn-cgi/access/certs";

    internal static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private const string DatabaseName = "house-todo.db";

    // Making a key and migrating a database took most of each test's time, so every test shares one key and starts from
    // a copy of one migrated database. The key is never disposed: the token library caches signers by key.
    private static readonly StubIssuer SharedStub = new();
    private static readonly Lazy<byte[]> MigratedDatabase = new(MigrateDatabase);

    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private readonly WebApplication app;
    private readonly HttpClientHandler handler = new() { AllowAutoRedirect = false, CheckCertificateRevocationList = true };
    private readonly HttpClient client;
    private readonly KeysHandler keys;

    private AccessApp(string[] settings, Action<WebApplication>? map, Action<IServiceCollection>? configureServices)
    {
        keys = new KeysHandler(Stub);
        File.WriteAllBytes(Path.Combine(folder, DatabaseName), MigratedDatabase.Value);
        string[] args = ["--environment", "Testing", "--urls", "http://127.0.0.1:0", $"--Storage:DatabasePath={Path.Combine(folder, DatabaseName)}", .. settings];
        app = Program.BuildApp(args, services =>
        {
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
            services.AddHttpClient(AccessAuthentication.KeysHttpClientName).ConfigurePrimaryHttpMessageHandler(() => keys);
            configureServices?.Invoke(services);
        });
        map?.Invoke(app);
        client = new HttpClient(handler, disposeHandler: false);
    }

    internal StubIssuer Stub { get; } = SharedStub;

    internal IReadOnlyList<Uri> KeyRequests => keys.Requests;

    /// <summary>Settings that make the default token's email, owner1@example.com, the house's owner.</summary>
    internal static string[] OwnerSettings { get; } = ["--Members:0:Email=owner1@example.com", "--Members:0:Role=Owner"];

    /// <summary>The three authentication settings, each as a command-line argument.</summary>
    internal static string[] Settings(string issuer = Issuer, string keysUrl = KeysUrl, string audience = Audience) =>
    [
        $"--{AccessAuthentication.IssuerKey}={issuer}",
        $"--{AccessAuthentication.KeysUrlKey}={keysUrl}",
        $"--{AccessAuthentication.AudienceKey}={audience}",
    ];

    internal static Task<AccessApp> StartAsync(params string[] settings) => StartAsync(null, settings);

    /// <summary>Starts the app after <paramref name="map"/> has added test-only endpoints to it.</summary>
    internal static Task<AccessApp> StartAsync(Action<WebApplication>? map, params string[] settings) => StartWithServicesAsync(null, map, settings);

    /// <summary>Starts the app with <paramref name="configureServices"/> run after the app's own registrations, so what it registers wins.</summary>
    internal static async Task<AccessApp> StartWithServicesAsync(Action<IServiceCollection>? configureServices, Action<WebApplication>? map, params string[] settings)
    {
        var access = new AccessApp(settings.Length == 0 ? Settings() : settings, map, configureServices);
        await access.app.StartAsync().ConfigureAwait(false);
        access.client.BaseAddress = new Uri(access.app.Urls.Single());
        return access;
    }

    /// <summary>A token the app should accept, unless a parameter is changed. A token starts an hour ago and lasts two.</summary>
    internal string Token(
        StubIssuer? signer = null,
        string issuer = Issuer,
        string audience = Audience,
        string? email = "owner1@example.com",
        TimeSpan? lifetime = null,
        TimeSpan? startsIn = null,
        bool hasStart = true,
        bool hasExpiry = true) =>
        (signer ?? Stub).CreateToken(
            issuer,
            audience,
            email,
            hasStart ? Now + (startsIn ?? TimeSpan.FromHours(-1)) : null,
            hasExpiry ? Now + (lifetime ?? TimeSpan.FromHours(1)) : null);

    internal Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => client.SendAsync(request);

    internal async Task<HttpResponseMessage> SendAsync(string path, HttpMethod? method = null, params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, new Uri(path, UriKind.Relative));
        foreach (var (name, value) in headers)
        {
            request.Headers.Add(name, value);
        }

        return await client.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>
    /// Loads the form's page with the sign-in token, reads the anti-forgery token from its markup and posts the fields with
    /// both and the same sign-in header. The token defaults to the one <see cref="Token"/> gives. A page that doesn't
    /// answer 200, has no anti-forgery token, or lacks one of the fields to post, fails the calling test before any post. A redirect in the answer is not followed.
    /// </summary>
    internal async Task<HttpResponseMessage> SubmitFormAsync(string path, IEnumerable<KeyValuePair<string, string>> fields, string? token = null)
    {
        token ??= Token();
        using var page = await SendWithTokenAsync(path, token).ConfigureAwait(false);
        if (page.StatusCode != HttpStatusCode.OK)
        {
            Assert.Fail($"Loading {path} answered {(int)page.StatusCode}, not 200.");
        }

        var html = await page.Content.ReadAsStringAsync().ConfigureAwait(false);
        var antiforgery = TestForms.TokenIn(html);
        var posted = fields.ToList();
        var known = TestForms.FieldNamesIn(html);
        var unknown = posted.Find(field => !known.Contains(field.Key));
        if (unknown.Key is not null)
        {
            Assert.Fail($"The form at {path} has no field named {unknown.Key}.");
        }

        return await PostOpenedAsync(path, antiforgery, posted, token).ConfigureAwait(false);
    }

    /// <summary>
    /// Loads <paramref name="pagePath"/> and posts the form holding the button with this accessible name, to the form's own action with its own
    /// hidden fields, the anti-forgery token among them. <paramref name="which"/> picks between buttons of the same name,
    /// counting from the top. A page with no such button fails the calling test. A redirect in the answer is not followed.
    /// </summary>
    internal async Task<HttpResponseMessage> PressAsync(string buttonName, int which = 0, string? token = null, string pagePath = "/")
    {
        var press = await LoadButtonAsync(buttonName, which, token, pagePath).ConfigureAwait(false);
        return await press().ConfigureAwait(false);
    }

    /// <summary>
    /// Loads the page as <see cref="PressAsync"/> does, and returns the press, for a test to change what is behind the loaded page first.
    /// </summary>
    internal async Task<Func<Task<HttpResponseMessage>>> LoadButtonAsync(string buttonName, int which = 0, string? token = null, string pagePath = "/")
    {
        token ??= Token();
        using var page = await SendWithTokenAsync(pagePath, token).ConfigureAwait(false);
        var forms = TestForms.FormsWithButton(await page.Content.ReadAsStringAsync().ConfigureAwait(false), buttonName);
        if (forms.Count <= which)
        {
            Assert.Fail($"The page has {forms.Count} buttons named {buttonName}.");
        }

        return async () =>
        {
            using var content = new FormUrlEncodedContent(forms[which].Hidden);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(forms[which].Action, UriKind.Relative)) { Content = content };
            request.Headers.Add(AccessAuthentication.TokenHeader, token);
            return await client.SendAsync(request).ConfigureAwait(false);
        };
    }

    /// <summary>
    /// Posts to <paramref name="path"/> with an anti-forgery token read earlier, loading no page, for a test to change
    /// what happens after that page was loaded. The sign-in token defaults to the one <see cref="Token"/> gives.
    /// </summary>
    internal async Task<HttpResponseMessage> PostOpenedAsync(string path, string antiforgery, IEnumerable<KeyValuePair<string, string>> fields, string? token = null)
    {
        using var content = new FormUrlEncodedContent([.. fields, new KeyValuePair<string, string>(TestForms.TokenField, antiforgery)]);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = content };
        request.Headers.Add(AccessAuthentication.TokenHeader, token ?? Token());
        return await client.SendAsync(request).ConfigureAwait(false);
    }

    /// <summary>
    /// Posts to <paramref name="path"/> with the anti-forgery token of <paramref name="tokenPagePath"/>, for a path whose own page
    /// doesn't load. Unlike <see cref="SubmitFormAsync"/>, it checks no field names.
    /// </summary>
    internal async Task<HttpResponseMessage> PostWithTokenFromAsync(string tokenPagePath, string path, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = Token();
        using var page = await SendWithTokenAsync(tokenPagePath, token).ConfigureAwait(false);
        var antiforgery = TestForms.TokenIn(await page.Content.ReadAsStringAsync().ConfigureAwait(false));
        return await PostOpenedAsync(path, antiforgery, fields, token).ConfigureAwait(false);
    }

    /// <summary>The routes of the endpoints in the app's <see cref="EndpointDataSource"/> and, separately, in the data sources in the route options.</summary>
    internal (IReadOnlyList<string?> Served, IReadOnlyList<string?> Registered) EndpointRoutes()
    {
        var served = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Select(e => e.RoutePattern.RawText).ToList();
        // The DI source does not list endpoints a branch maps through its own data source (checked by calling
        // MapRazorPages() on the branch: the DI list stayed the same), so the registered sources are read as well.
        var options = app.Services.GetRequiredService<IOptions<RouteOptions>>().Value;
        var sources = (IEnumerable<EndpointDataSource>)typeof(RouteOptions)
            .GetProperty("EndpointDataSources", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .GetValue(options)!;
        var registered = sources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Select(e => e.RoutePattern.RawText).ToList();
        return (served, registered);
    }

    internal Task<HttpResponseMessage> SendWithTokenAsync(string path, string token) =>
        SendAsync(path, null, (AccessAuthentication.TokenHeader, token));

    public void Dispose()
    {
        client.Dispose();
        handler.Dispose();
        ((IDisposable)app).Dispose();
        keys.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>The bytes of a database the app's own storage code has created, migrated and seeded with the house.</summary>
    private static byte[] MigrateDatabase()
    {
        var folder = Directory.CreateTempSubdirectory("house-todo-list-template-").FullName;
        try
        {
            var path = Path.Combine(folder, DatabaseName);
            using (var services = new ServiceCollection().AddLogging().AddStorage(path).BuildServiceProvider())
            {
                services.MigrateAndSeedStorage();
            }

            return File.ReadAllBytes(path);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class KeysHandler(StubIssuer stub) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(stub.KeySetJson) });
        }
    }
}
