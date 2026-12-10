using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace HouseTodoList.Web;

/// <summary>Validates the Cloudflare Access token on every request (ADR 0007).</summary>
internal static class AccessAuthentication
{
    internal const string IssuerKey = "Authentication:Issuer";
    internal const string KeysUrlKey = "Authentication:KeysUrl";
    internal const string AudienceKey = "Authentication:Audience";

    /// <summary>The header Access puts its signed token in. Nothing else carries identity: not Authorization, the email header or the cookie.</summary>
    internal const string TokenHeader = "Cf-Access-Jwt-Assertion";

    /// <summary>The named HttpClient that fetches the signing keys. Tests give it a handler that serves their stub issuer.</summary>
    internal const string KeysHttpClientName = "AccessKeys";

    private const string EmailClaim = "email";

    /// <summary>The email the verified token carries, as Access sent it, or null if there is none.</summary>
    internal static string? EmailOf(ClaimsPrincipal user) => user.FindFirst(EmailClaim)?.Value;

    /// <summary>Requires a valid token on every endpoint that doesn't opt out with AllowAnonymous. Throws if the settings are missing.</summary>
    internal static IServiceCollection AddAccessAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var issuer = Required(configuration, IssuerKey);
        var keysUrl = Required(configuration, KeysUrlKey);
        var audience = Required(configuration, AudienceKey);

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient(KeysHttpClientName);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IHttpClientFactory, TimeProvider>((options, clients, time) =>
            {
                options.MapInboundClaims = false;
                options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    keysUrl,
                    new KeySetRetriever(),
                    new HttpDocumentRetriever(clients.CreateClient(KeysHttpClientName)) { RequireHttps = true });
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = issuer,
                    ValidAudience = audience,
                    LifetimeValidator = (notBefore, expires, _, _) => IsCurrent(time.GetUtcNow().UtcDateTime, notBefore, expires),
                };
                options.Events = new JwtBearerEvents { OnMessageReceived = ReadAccessHeader, OnTokenValidated = RequireEmail };
            });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{key} is not configured. Set it, as no setting turns authentication off.");

    /// <summary>Checks the lifetime against the injected clock. A token with no expiry or no start is refused.</summary>
    private static bool IsCurrent(DateTime now, DateTime? notBefore, DateTime? expires) =>
        expires > now && notBefore <= now;

    /// <summary>Takes the token from the Access header only. Without it the request is anonymous, and the Authorization header is never read.</summary>
    private static Task ReadAccessHeader(MessageReceivedContext context)
    {
        var header = context.Request.Headers[TokenHeader];
        if (StringValues.IsNullOrEmpty(header))
        {
            context.NoResult();
        }
        else
        {
            context.Token = header.ToString();
        }

        return Task.CompletedTask;
    }

    /// <summary>Refuses tokens with no email, such as service tokens.</summary>
    private static Task RequireEmail(TokenValidatedContext context)
    {
        if (string.IsNullOrWhiteSpace(context.Principal!.FindFirst(EmailClaim)?.Value))
        {
            context.Fail("The token has no email claim.");
        }

        return Task.CompletedTask;
    }

    /// <summary>Reads Access's keys URL, which serves a bare JSON Web Key Set rather than an OpenID Connect discovery document.</summary>
    private sealed class KeySetRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(string address, IDocumentRetriever retriever, CancellationToken cancel)
        {
            var json = await retriever.GetDocumentAsync(address, cancel).ConfigureAwait(false);
            var configuration = new OpenIdConnectConfiguration();
            foreach (var key in new JsonWebKeySet(json).GetSigningKeys())
            {
                configuration.SigningKeys.Add(key);
            }

            return configuration;
        }
    }
}
