using System.Security.Cryptography.X509Certificates;
using HouseTodoList.LocalIssuer;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

/// <summary>
/// The real app with its Development settings and the real stub issuer forwarding to it, as a developer runs them.
/// The stub, which has the clock the tests share with the app, is the one a client signs in at.
/// </summary>
internal sealed class SignInApp : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private readonly WebApplication app;
    private readonly HttpClientHandler keysHandler = new();
    private readonly X509Certificate2? certificate;

    private SignInApp(LocalIssuerHost stub, string keysUrl, X509Certificate2? certificate, string[] members)
    {
        Stub = stub;
        this.certificate = certificate;
        if (certificate is not null)
        {
            var thumbprint = certificate.Thumbprint;
            keysHandler.ServerCertificateCustomValidationCallback = (_, presented, _, _) =>
                presented is not null && string.Equals(presented.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase);
        }

        app = Program.BuildApp(
            [
                "--environment", "Development",
                "--contentRoot", SourceTree.WebProject,
                "--urls", "http://127.0.0.1:0",
                $"--Storage:DatabasePath={Path.Combine(folder, "house-todo.db")}",
                $"--{AccessAuthentication.KeysUrlKey}={keysUrl}{LocalIssuerApp.KeysPath}",
                .. members,
            ],
            services =>
            {
                services.AddSingleton<TimeProvider>(stub.Clock);
                services.AddHttpClient(AccessAuthentication.KeysHttpClientName).ConfigurePrimaryHttpMessageHandler(() => keysHandler);
            });
    }

    /// <summary>The stub a client signs in at and requests pages through.</summary>
    internal LocalIssuerHost Stub { get; }

    internal string Address => app.Urls.Single();

    /// <summary>Starts the app and a stub serving its keys over HTTPS, with the stub forwarding to the app. The app trusts only the stub's one test certificate.</summary>
    internal static async Task<SignInApp> StartWithHttpsKeysAsync(params string[] members)
    {
        var certificate = TestCertificate.Create();
        var stub = await LocalIssuerHost.StartHttpsAsync("https://127.0.0.1:0", certificate).ConfigureAwait(false);
        return await StartAppAsync(stub, stub.Address, certificate, members).ConfigureAwait(false);
    }

    /// <summary>Starts the app and one plain HTTP stub that forwards to it and is also where the app is told to read its keys.</summary>
    internal static async Task<SignInApp> StartWithPlainKeysAsync(params string[] members)
    {
        var stub = await LocalIssuerHost.StartAsync().ConfigureAwait(false);
        return await StartAppAsync(stub, stub.Address, null, members).ConfigureAwait(false);
    }

    /// <summary>Starts the app alone, as the Development settings leave it, with no members unless given.</summary>
    internal static Task<SignInApp> StartAloneAsync() => StartWithPlainKeysAsync();

    /// <summary>Signs in at the stub as the email and returns the <c>Cookie</c> header it asked the client to send.</summary>
    internal async Task<string> SignInAsync(string email)
    {
        using var response = await Stub.PostEmailAsync(Uri.EscapeDataString(email)).ConfigureAwait(false);
        return Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
    }

    internal async Task<HttpResponseMessage> GetThroughTheStubAsync(string path, string cookie) => await Stub.GetAsync(path, cookie).ConfigureAwait(false);

    /// <summary>Requests the path from the app itself, with no token.</summary>
    internal async Task<HttpResponseMessage> GetDirectlyAsync(string path)
    {
        using var client = new HttpClient { BaseAddress = new Uri(Address) };
        return await client.GetAsync(new Uri(path, UriKind.Relative)).ConfigureAwait(false);
    }

    public void Dispose()
    {
        ((IDisposable)app).Dispose();
        keysHandler.Dispose();
        Stub.Dispose();
        certificate?.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    private static async Task<SignInApp> StartAppAsync(LocalIssuerHost stub, string keysUrl, X509Certificate2? certificate, string[] members)
    {
        var signIn = new SignInApp(stub, keysUrl, certificate, members);
        await signIn.app.StartAsync().ConfigureAwait(false);
        stub.ForwardTo(signIn.Address);
        return signIn;
    }
}
