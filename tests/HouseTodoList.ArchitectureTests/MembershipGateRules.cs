using System.Net;
using HouseTodoList.TestIssuer;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.ArchitectureTests;

/// <summary>
/// Only house members get past sign-in (#103). Every endpoint the app maps is requested by a signed-in stranger,
/// and each must answer with the holding page before its handler runs. The walk reads the endpoints from the app,
/// so a page or endpoint added later is walked without changing this file, and a change of middleware order that
/// lets a stranger through fails here.
/// </summary>
public sealed class MembershipGateRules : IAsyncLifetime, IDisposable
{
    private const string Issuer = "https://team.example.test";
    private const string Audience = "the-access-application";
    private const string MemberEmail = "member@example.com";
    private const string StrangerEmail = "stranger@example.com";
    private const string HoldingPageText = "haven't been invited to a house yet";

    private static readonly string[] MethodsForEndpointsWithoutAMethodList = ["GET", "POST"];

    /// <summary>
    /// Requests the gate doesn't refuse yet, each with its issue. Either answer is accepted for them, so the factory's
    /// fix doesn't turn this owner-only test red. Remove an entry once its fix is merged.
    /// </summary>
    private static readonly (string Method, string Path)[] KnownGaps =
    [
        // #122: the holding page's exemption matches the path whatever the method.
        ("POST", "/not-invited"),
    ];

    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-gate-").FullName;
    private readonly StubIssuer issuer = new();
    private readonly HttpClientHandler handler = new() { AllowAutoRedirect = false, CheckCertificateRevocationList = true };
    private readonly HttpClient client;
    private readonly WebApplication app;

    public MembershipGateRules()
    {
        app = Program.BuildApp(
            [
                "--environment", "Testing",
                "--urls", "http://127.0.0.1:0",
                $"--Storage:DatabasePath={Path.Combine(folder, "house-todo.db")}",
                $"--{AccessAuthentication.IssuerKey}={Issuer}",
                $"--{AccessAuthentication.KeysUrlKey}={Issuer}/cdn-cgi/access/certs",
                $"--{AccessAuthentication.AudienceKey}={Audience}",
                $"--Members:0:Email={MemberEmail}",
                "--Members:0:Role=Owner",
            ],
            services => services.AddHttpClient(AccessAuthentication.KeysHttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new KeysHandler(issuer)));
        client = new HttpClient(handler, disposeHandler: false);
    }

    public async Task InitializeAsync()
    {
        await app.StartAsync().ConfigureAwait(false);
        client.BaseAddress = new Uri(app.Urls.Single());
    }

    [Fact]
    public async Task EveryEndpointShowsAStrangerTheHoldingPage()
    {
        var token = Token(StrangerEmail);
        var letThrough = new List<string>();
        foreach (var (method, path) in Requests(app).Except(KnownGaps))
        {
            using var response = await SendAsync(method, path, token);
            var body = await response.Content.ReadAsStringAsync();
            if (response.StatusCode != HttpStatusCode.Forbidden || !body.Contains(HoldingPageText, StringComparison.Ordinal))
            {
                letThrough.Add($"{method} {path} ({(int)response.StatusCode})");
            }
        }

        Assert.True(
            letThrough.Count == 0,
            $"A signed-in stranger got past the membership gate at: {string.Join(", ", letThrough)}. Every endpoint except the anonymous ones must answer a non-member with the holding page.");
    }

    [Fact]
    public async Task TheWalkFindsTheHomeAndHoldingPagesAndAMemberGetsIn()
    {
        // Guards the walk itself: if it found no pages, or the gate refused everyone, the test above would prove nothing.
        var paths = Requests(app).Select(request => request.Path).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("/", paths);
        Assert.Contains("/not-invited", paths);

        using var response = await SendAsync("GET", "/", Token(MemberEmail));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(HoldingPageText, body, StringComparison.Ordinal);
    }

    public async Task DisposeAsync()
    {
        await app.StopAsync().ConfigureAwait(false);
        await app.DisposeAsync().ConfigureAwait(false);
    }

    public void Dispose()
    {
        client.Dispose();
        handler.Dispose();
        issuer.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// One request per method for each endpoint that needs a signed-in user, with any route parameter filled in.
    /// An endpoint with no method list (a Razor page) is requested with GET and POST, since a page's POST handler
    /// is where it would change data.
    /// </summary>
    private static List<(string Method, string Path)> Requests(WebApplication app) =>
        ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is null)
            .SelectMany(endpoint =>
                (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods is { Count: > 0 } methods ? methods : MethodsForEndpointsWithoutAMethodList)
                    .Select(method => (method, PathFor(endpoint.RoutePattern))))
            .Distinct()
            .ToList();

    /// <summary>
    /// The route as a path a request can use, with "1" for each parameter. A constrained parameter isn't filled in:
    /// a value the constraint rejects would match no endpoint, and the holding page would then prove nothing.
    /// </summary>
    private static string PathFor(RoutePattern pattern) =>
        "/" + string.Join("/", pattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(part => part switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternParameterPart { ParameterPolicies.Count: 0 } => "1",
            RoutePatternSeparatorPart separator => separator.Content,
            _ => throw new InvalidOperationException($"The walk can't build a path for route '{pattern.RawText}'. Teach {nameof(PathFor)} its part."),
        }))));

    private string Token(string email) =>
        issuer.CreateToken(Issuer, Audience, email, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1));

    private async Task<HttpResponseMessage> SendAsync(string method, string path, string token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        request.Headers.Add(AccessAuthentication.TokenHeader, token);
        return await client.SendAsync(request).ConfigureAwait(false);
    }

    private sealed class KeysHandler(StubIssuer issuer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(issuer.KeySetJson) });
    }
}
