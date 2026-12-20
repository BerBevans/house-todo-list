using System.Net;
using System.Security.Cryptography;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HouseTodoList.UnitTests;

public sealed class DataProtectionTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private readonly string otherFolder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private readonly string contentRoot = Directory.CreateTempSubdirectory("house-todo-list-content-").FullName;
    private readonly string otherContentRoot = Directory.CreateTempSubdirectory("house-todo-list-content-").FullName;

    private string KeysFolder => Path.Combine(folder, "keys");

    public void Dispose()
    {
        foreach (var path in new[] { folder, otherFolder, contentRoot, otherContentRoot })
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task StartingCreatesAKeysFolderBesideTheDatabaseAndNoneInTheContentRoot()
    {
        await using var app = Build(folder, contentRoot);

        Assert.Equal(contentRoot, app.Environment.ContentRootPath.TrimEnd(Path.DirectorySeparatorChar));
        Assert.NotEmpty(Directory.GetFiles(KeysFolder));
        Assert.False(Directory.Exists(Path.Combine(contentRoot, "keys")));
    }

    [Fact]
    public async Task ARestartedAppFromAnotherContentRootUnprotectsWhatTheFirstProtected()
    {
        string protectedValue;
        await using (var first = Build(folder, contentRoot))
        {
            protectedValue = Protector(first).Protect("a token");
        }

        await using var second = Build(folder, otherContentRoot);

        Assert.Equal("a token", Protector(second).Unprotect(protectedValue));
    }

    [Fact]
    public async Task AnAppWithItsOwnKeysFolderRefusesWhatAnotherAppProtected()
    {
        await using var first = Build(folder, contentRoot);
        var protectedValue = Protector(first).Protect("a token");
        await using var second = Build(otherFolder, otherContentRoot);

        Assert.ThrowsAny<CryptographicException>(() => Protector(second).Unprotect(protectedValue));
    }

    [Fact]
    public async Task AStartFromAnotherContentRootReusesTheExistingKeysAndCreatesNoNewOne()
    {
        await Build(folder, contentRoot).DisposeAsync();
        var before = Directory.GetFiles(KeysFolder).Order().ToList();

        await Build(folder, otherContentRoot).DisposeAsync();

        Assert.Equal(before, Directory.GetFiles(KeysFolder).Order().ToList());
    }

    [Fact]
    public void AKeysPathThatIsAFileStopsTheAppAndTheLoggedErrorNamesTheFolder()
    {
        File.WriteAllText(KeysFolder, "not a folder");
        using var logs = new RecordingLoggerProvider();

        var error = Assert.Throws<InvalidOperationException>(() => Build(folder, contentRoot, logs));

        Assert.Contains(KeysFolder, error.Message, StringComparison.Ordinal);
        Assert.Contains(logs.Messages, message => message.Contains(KeysFolder, StringComparison.Ordinal));
    }

    [Fact]
    public void AMissingDatabaseFolderFailsInStorageAndCreatesNeitherTheFolderNorKeys()
    {
        var missing = Path.Combine(folder, "missing");

        var error = Assert.Throws<InvalidOperationException>(() => Build(missing, contentRoot));

        Assert.Contains("could not be created, migrated or seeded", error.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(missing));
    }

    [Fact]
    public async Task TheHealthEndpointStillAnswersWithTheKeysInPlace()
    {
        await using var app = Build(folder, contentRoot);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync(new Uri(Program.HealthPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void TheKeysFolderIsIgnoredByGit()
    {
        var lines = File.ReadAllLines(Path.Combine(SourceTree.Root, ".gitignore"));

        Assert.Contains("keys/", lines);
    }

    private static WebApplication Build(string databaseFolder, string contentRoot, ILoggerProvider? logs = null) =>
        Program.BuildApp(
            ["--environment", "Testing", "--urls", "http://127.0.0.1:0", "--contentRoot", contentRoot, $"--Storage:DatabasePath={Path.Combine(databaseFolder, "house-todo.db")}", .. AccessApp.Settings()],
            services =>
            {
                if (logs is not null)
                {
                    services.AddSingleton(logs);
                }
            });

    private static IDataProtector Protector(WebApplication app) =>
        app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        private readonly List<string> messages = [];

        internal IReadOnlyList<string> Messages => messages;

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            messages.Add(formatter(state, exception));
    }
}
