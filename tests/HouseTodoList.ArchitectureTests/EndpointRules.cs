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
/// </summary>
public sealed class EndpointRules : IDisposable
{
    /// <summary>The routes that may be reached without signing in, and why.</summary>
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
            $"These endpoints allow anonymous access but are not in {nameof(AnonymousRoutes)}: {string.Join(", ", unlisted)}. Remove AllowAnonymous, or list the route if it must be public.");
    }

    [Fact]
    public void EndpointsWithoutTheirOwnPolicyRequireASignedInUser()
    {
        var fallback = app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value.FallbackPolicy;

        Assert.True(
            fallback?.Requirements.OfType<DenyAnonymousAuthorizationRequirement>().Any() == true,
            "The fallback authorization policy must require an authenticated user, or every endpoint without its own policy is public.");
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
        app.MapGet("/signed-in-only", () => "closed");

        Assert.Equal(["/not-listed"], UnlistedAnonymousEndpoints(app));
    }

    public void Dispose()
    {
        ((IDisposable)app).Dispose();
        Directory.Delete(folder, recursive: true);
    }

    private static List<string> UnlistedAnonymousEndpoints(WebApplication app) =>
        Endpoints(app)
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint is RouteEndpoint route ? route.RoutePattern.RawText ?? "" : endpoint.DisplayName ?? "(unnamed endpoint)")
            .Where(name => !AnonymousRoutes.Contains(name, StringComparer.Ordinal))
            .ToList();

    private static IEnumerable<Endpoint> Endpoints(IEndpointRouteBuilder routes) =>
        routes.DataSources.SelectMany(source => source.Endpoints);
}
