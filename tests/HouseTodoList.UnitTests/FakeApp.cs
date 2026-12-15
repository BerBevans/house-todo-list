using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace HouseTodoList.UnitTests;

/// <summary>A downstream app on a loopback port the system picks. It records every request it receives and answers 200 unless told how to respond.</summary>
internal sealed class FakeApp : IDisposable
{
    private readonly WebApplication app;
    private readonly ConcurrentQueue<ReceivedRequest> received = new();

    private FakeApp(WebApplication app) => this.app = app;

    internal string Address => app.Urls.Single();

    internal IReadOnlyList<ReceivedRequest> Received => [.. received];

    internal static async Task<FakeApp> StartAsync(Func<HttpContext, Task>? respond = null)
    {
        var app = WebApplication.CreateBuilder(["--urls", "http://127.0.0.1:0"]).Build();
        var fake = new FakeApp(app);
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body);
            var body = await reader.ReadToEndAsync(context.RequestAborted).ConfigureAwait(false);
            var headers = context.Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            fake.received.Enqueue(new ReceivedRequest(context.Request.Method, context.Request.Path + context.Request.QueryString, context.Request.Host.ToString(), headers, body));
            await (respond?.Invoke(context) ?? context.Response.WriteAsync("from the app", context.RequestAborted)).ConfigureAwait(false);
        });
        await app.StartAsync().ConfigureAwait(false);
        return fake;
    }

    public void Dispose() => ((IDisposable)app).Dispose();

    internal sealed record ReceivedRequest(string Method, string PathAndQuery, string Host, Dictionary<string, string?[]> Headers, string Body)
    {
        internal string?[] Header(string name) => Headers.TryGetValue(name, out var values) ? values : [];
    }
}
