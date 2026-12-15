using System.Net;
using Yarp.ReverseProxy.Forwarder;

namespace HouseTodoList.LocalIssuer;

/// <summary>Forwards a signed-in request to the app, with a freshly signed token for the chosen email in place of any the request carried.</summary>
internal sealed class AppForwarder : IDisposable
{
    internal const string TokenHeader = "Cf-Access-Jwt-Assertion";

    private readonly IHttpForwarder forwarder;
    private readonly TokenSigner signer;
    private readonly string appUrl;
    private readonly HttpMessageInvoker client = new(new SocketsHttpHandler
    {
        UseProxy = false,
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.None,
        UseCookies = false,
    });

    public AppForwarder(IHttpForwarder forwarder, TokenSigner signer, string appUrl)
    {
        this.forwarder = forwarder;
        this.signer = signer;
        this.appUrl = appUrl;
    }

    internal async Task<IResult> ForwardAsync(HttpContext context, string email)
    {
        ArgumentNullException.ThrowIfNull(context);
        await forwarder.SendAsync(context, appUrl, client, new ForwarderRequestConfig(), new SignedInTransformer(signer.Sign(email)), context.RequestAborted).ConfigureAwait(false);
        return Results.Empty;
    }

    public void Dispose() => client.Dispose();

    private sealed class SignedInTransformer(string token) : HttpTransformer
    {
        public override async ValueTask TransformRequestAsync(HttpContext httpContext, HttpRequestMessage proxyRequest, string destinationPrefix, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(httpContext);
            ArgumentNullException.ThrowIfNull(proxyRequest);
            await base.TransformRequestAsync(httpContext, proxyRequest, destinationPrefix, cancellationToken).ConfigureAwait(false);

            proxyRequest.Headers.Host = httpContext.Request.Host.Value;
            proxyRequest.Headers.Remove(TokenHeader);
            proxyRequest.Headers.TryAddWithoutValidation(TokenHeader, token);

            proxyRequest.Headers.Remove("Cookie");
            var kept = httpContext.Request.Headers.Cookie
                .SelectMany(header => header?.Split(';') ?? [])
                .Select(cookie => cookie.Trim())
                .Where(cookie => cookie.Length > 0 && !cookie.StartsWith(EmailCookie.Name + "=", StringComparison.Ordinal))
                .ToList();
            if (kept.Count > 0)
            {
                proxyRequest.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", kept));
            }
        }
    }
}
