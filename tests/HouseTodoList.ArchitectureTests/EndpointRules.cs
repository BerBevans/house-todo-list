using HouseTodoList.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HouseTodoList.ArchitectureTests;

/// <summary>
/// Every endpoint needs a signed-in user unless its route is listed in <see cref="AnonymousRoutes"/> (ADR 0007).
/// Access lets any Google account through, so an endpoint opened by mistake would show the house to a stranger.
/// To open an endpoint on purpose, add its route to the list in a PR the owner reviews.
/// Known limits: these rules check what each endpoint's policy requires, not how it is evaluated. A custom
/// authorization handler or result handler that lets requests through, or middleware that answers before
/// authentication runs (static files, say), isn't caught here.
/// </summary>
public sealed class EndpointRules : IDisposable
{
    /// <summary>
    /// The routes that may be reached without signing in, and why. Each is the endpoint's route pattern as
    /// written: a minimal API route starts with a slash, a Razor page's doesn't ("Index", and "" for the root).
    /// </summary>
    private static readonly string[] AnonymousRoutes =
    [
        // The deploy calls it on the server's loopback address, without an Access token.
        "/healthz",
    ];

    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-arch-").FullName;
    private readonly WebApplication app;

    public EndpointRules()
    {
        app = Program.BuildApp(
        [
            "--environment", "Testing",
            $"--Storage:DatabasePath={Path.Combine(folder, "house-todo.db")}",
            $"--{AccessAuthentication.IssuerKey}=https://team.example.test",
            $"--{AccessAuthentication.KeysUrlKey}=https://team.example.test/cdn-cgi/access/certs",
            $"--{AccessAuthentication.AudienceKey}=the-access-application",
        ]);
    }

    [Fact]
    public void OnlyListedEndpointsAllowAnonymousAccess()
    {
        var unlisted = UnlistedAnonymousEndpoints(app);

        Assert.True(
            unlisted.Count == 0,
            $"These endpoints allow anonymous access but {nameof(AnonymousRoutes)} doesn't account for them (each listed route may have one endpoint): {string.Join(", ", unlisted)}. Remove AllowAnonymous or ShortCircuit, or list the route if it must be public.");
    }

    [Fact]
    public async Task EveryOtherEndpointRequiresASignedInUser()
    {
        var open = await EndpointsWhosePolicyLetsAnonymousUsersInAsync(app);

        Assert.True(
            open.Count == 0,
            $"These endpoints have an authorization policy that doesn't require a signed-in user: {string.Join(", ", open)}. Build every policy on RequireAuthenticatedUser().");
    }

    [Fact]
    public void UnmatchedRequestsRequireASignedInUser()
    {
        var fallback = app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value.FallbackPolicy;

        Assert.True(
            RequiresASignedInUser(fallback),
            "The fallback authorization policy must require an authenticated user, or every endpoint without its own policy is public.");
    }

    [Fact]
    public void TheAppIsNamedAfterTheWebAssembly()
    {
        // Razor Pages finds pages in the application's assembly. Named after the test host instead, the app has
        // no pages here and these rules would pass without seeing them.
        Assert.Equal(typeof(Program).Assembly.GetName().Name, app.Environment.ApplicationName);
    }

    [Fact]
    public void EveryListedRouteIsAnEndpoint()
    {
        var routes = Endpoints(app).OfType<RouteEndpoint>().Select(e => e.RoutePattern.RawText).ToHashSet(StringComparer.Ordinal);

        var stale = AnonymousRoutes.Where(route => !routes.Contains(route)).ToList();

        Assert.True(stale.Count == 0, $"{nameof(AnonymousRoutes)} lists routes that no endpoint has: {string.Join(", ", stale)}. Remove them.");
    }

    [Fact]
    public void AnUnlistedAnonymousEndpointIsReported()
    {
        app.MapGet("/not-listed", () => "open").AllowAnonymous();
        app.MapGet("/short-circuit", () => "open").ShortCircuit();
        app.MapGet("/signed-in-only", () => "closed");
        app.MapPost(Program.HealthPath, () => "open").AllowAnonymous();

        Assert.Equal(["/healthz (2 endpoints)", "/not-listed", "/short-circuit"], UnlistedAnonymousEndpoints(app));
    }

    [Fact]
    public async Task AnEndpointWithAPolicyThatLetsAnyoneInIsReported()
    {
        app.MapGet("/anyone", () => "open").RequireAuthorization(policy => policy.RequireAssertion(_ => true));
        app.MapGet("/signed-in-by-policy", () => "closed").RequireAuthorization(policy => policy.RequireAuthenticatedUser().RequireClaim("email"));
        app.MapGet("/signed-in-by-default", () => "closed").RequireAuthorization();
        app.MapGet("/signed-in-by-fallback", () => "closed");

        Assert.Equal(["/anyone"], await EndpointsWhosePolicyLetsAnonymousUsersInAsync(app));
    }

    public void Dispose()
    {
        ((IDisposable)app).Dispose();
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// The anonymous endpoints the list doesn't account for: any whose route isn't listed, and any listed route
    /// with more than one, so a second handler can't be opened at a listed route without changing this file.
    /// </summary>
    private static List<string> UnlistedAnonymousEndpoints(WebApplication app) =>
        Endpoints(app)
            .Where(AllowsAnonymous)
            .GroupBy(Name, StringComparer.Ordinal)
            .Where(route => !AnonymousRoutes.Contains(route.Key, StringComparer.Ordinal) || route.Count() > 1)
            .Select(route => route.Count() > 1 ? $"{route.Key} ({route.Count()} endpoints)" : route.Key)
            .ToList();

    /// <summary>
    /// The endpoints, other than those that allow anonymous access, whose policy doesn't require a signed-in
    /// user. The policy is worked out as the authorization middleware does it: the endpoint's own authorization
    /// metadata, or the fallback policy when it has none, plus any requirements the endpoint carries.
    /// </summary>
    private static async Task<List<string>> EndpointsWhosePolicyLetsAnonymousUsersInAsync(WebApplication app)
    {
        var provider = app.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var open = new List<string>();
        foreach (var endpoint in Endpoints(app).Where(e => !AllowsAnonymous(e)))
        {
            var policy = await AuthorizationPolicy.CombineAsync(
                provider,
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
                endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>()).ConfigureAwait(false);
            var requirements = endpoint.Metadata.GetOrderedMetadata<IAuthorizationRequirementData>()
                .SelectMany(data => data.GetRequirements())
                .ToList();
            if (requirements.Count > 0)
            {
                var builder = new AuthorizationPolicyBuilder().AddRequirements([.. requirements]);
                policy = policy is null ? builder.Build() : AuthorizationPolicy.Combine(policy, builder.Build());
            }

            if (!RequiresASignedInUser(policy))
            {
                open.Add(Name(endpoint));
            }
        }

        return open;
    }

    private static bool RequiresASignedInUser(AuthorizationPolicy? policy) =>
        policy?.Requirements.OfType<DenyAnonymousAuthorizationRequirement>().Any() == true;

    /// <summary>
    /// True if anyone can reach the endpoint: it allows anonymous access, or it short-circuits, which runs it
    /// in routing, before authorization. The short-circuit metadata type isn't public, so it is matched by
    /// name; <see cref="AnUnlistedAnonymousEndpointIsReported"/> fails if a framework update renames it.
    /// </summary>
    private static bool AllowsAnonymous(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
        || endpoint.Metadata.Any(item => item.GetType().FullName == "Microsoft.AspNetCore.Routing.ShortCircuit.ShortCircuitMetadata");

    private static string Name(Endpoint endpoint) =>
        endpoint is RouteEndpoint route ? route.RoutePattern.RawText ?? "" : endpoint.DisplayName ?? "(unnamed endpoint)";

    private static IEnumerable<Endpoint> Endpoints(IEndpointRouteBuilder routes) =>
        routes.DataSources.SelectMany(source => source.Endpoints);
}
