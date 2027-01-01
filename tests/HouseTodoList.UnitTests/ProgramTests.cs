using System.Net;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using HouseTodoList.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HouseTodoList.UnitTests;

public sealed class ProgramTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;

    private string DatabaseArgument => $"--Storage:DatabasePath={Path.Combine(folder, "house-todo.db")}";

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task BuildAppBuildsAnAppForTheCurrentEnvironment()
    {
        await using var app = Program.BuildApp(["--environment", "Testing", DatabaseArgument, .. AccessApp.Settings()]);

        Assert.True(app.Environment.IsEnvironment("Testing"));
    }

    [Fact]
    public async Task TheHealthEndpointSaysTheAppIsHealthy()
    {
        await using var app = Program.BuildApp(["--environment", "Testing", "--urls", "http://127.0.0.1:0", DatabaseArgument, .. AccessApp.Settings()]);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync(new Uri(Program.HealthPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void StartingWithoutADatabasePathFailsNamingTheConfigurationKey()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Program.BuildApp(["--environment", "Testing"]));

        Assert.Contains("Storage:DatabasePath", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartingStoresTheConfiguredMembersAndRestartingDoesNotDuplicateThem()
    {
        string[] args = ["--environment", "Production", DatabaseArgument, .. AccessApp.Settings(), "--Members:0:Email=Alex@Example.com", "--Members:0:Role=owner", "--Members:1:Email=sam@example.com", "--Members:1:Role=Helper"];

        await Program.BuildApp(args).DisposeAsync();

        await using var app = Program.BuildApp(args);
        var members = await ListMembersAsync(app);

        Assert.Equal(
            [("alex@example.com", MemberRole.Owner), ("sam@example.com", MemberRole.Helper)],
            members.Select(m => (m.Email, m.Role)));
    }

    [Fact]
    public void ProductionWithNoMembersConfiguredRefusesToStartAndSaysSo()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Program.BuildApp(["--environment", "Production", DatabaseArgument, .. AccessApp.Settings()]));

        Assert.Contains("No members are configured", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DevelopmentWithNoMembersConfiguredStartsWithNoMembers()
    {
        await using var app = Program.BuildApp(["--environment", "Development", DatabaseArgument, .. AccessApp.Settings()]);

        Assert.Empty(await ListMembersAsync(app));
    }

    [Fact]
    public void InvalidMembersRefuseToStartNamingTheProblem()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => Program.BuildApp(["--environment", "Testing", DatabaseArgument, .. AccessApp.Settings(), "--Members:0:Email=alex", "--Members:0:Role=Owner"]));

        Assert.Contains("Member 0", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("missing/house-todo.db", "Owner", "could not be created, migrated or seeded")]
    [InlineData("blocked/house-todo.db", "Owner", "keys folder")]
    [InlineData("house-todo.db", "Nobody", "Member 0")]
    public void AFailedStartDisposesTheLoggerAfterLoggingWhy(string database, string role, string reason)
    {
        Directory.CreateDirectory(Path.Combine(folder, "blocked"));
        File.WriteAllText(Path.Combine(folder, "blocked", Program.KeysFolderName), "not a folder");
        var events = new List<string>();

        var error = Assert.Throws<InvalidOperationException>(() => Program.BuildApp(
            ["--environment", "Testing", $"--Storage:DatabasePath={Path.Combine(folder, database)}", .. AccessApp.Settings(), "--Members:0:Email=alex@example.com", $"--Members:0:Role={role}"],
            services => services.AddSingleton<ILoggerProvider>(_ => new EventLoggerProvider(events))));

        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
        Assert.Contains(reason, events[^2], StringComparison.Ordinal);
        Assert.Equal(EventLoggerProvider.Disposed, events[^1]);
    }

    [Theory]
    [InlineData("Production", "/data/house-todo.db")]
    [InlineData("Development", "house-todo.dev.db")]
    public async Task TheEnvironmentSettingsSupplyTheDatabasePath(string environment, string expected)
    {
        var settings = Path.Combine(AppContext.BaseDirectory, $"appsettings.{environment}.json");
        var configured = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(settings))
            .RootElement.GetProperty("Storage").GetProperty("DatabasePath").GetString();

        Assert.Equal(expected, configured);
    }

    private static async Task<IReadOnlyList<Member>> ListMembersAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var houseId = (await scope.ServiceProvider.GetRequiredService<IHouseRepository>().GetHouseAsync().ConfigureAwait(false)).Id;
        return await scope.ServiceProvider.GetRequiredService<IMemberRepository>().ListAsync(houseId).ConfigureAwait(false);
    }

    /// <summary>Records each critical message, then its own disposal. The container disposes only what it creates, so register it with a factory.</summary>
    private sealed class EventLoggerProvider(List<string> events) : ILoggerProvider, ILogger
    {
        internal const string Disposed = "disposed";

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose() => events.Add(Disposed);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Critical;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            events.Add(formatter(state, exception));
    }
}
