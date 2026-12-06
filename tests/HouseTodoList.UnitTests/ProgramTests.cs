using System.Net;
using HouseTodoList.Web;
using Microsoft.Extensions.Hosting;

namespace HouseTodoList.UnitTests;

public sealed class ProgramTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;

    private string DatabaseArgument => $"--Storage:DatabasePath={Path.Combine(folder, "house-todo.db")}";

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task BuildAppBuildsAnAppForTheCurrentEnvironment()
    {
        await using var app = Program.BuildApp(["--environment", "Testing", DatabaseArgument]);

        Assert.True(app.Environment.IsEnvironment("Testing"));
    }

    [Fact]
    public async Task TheHealthEndpointSaysTheAppIsHealthy()
    {
        await using var app = Program.BuildApp(["--environment", "Testing", "--urls", "http://127.0.0.1:0", DatabaseArgument]);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync(new Uri(Program.HealthPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void StartingWithoutADatabasePathFailsNamingTheConfigurationKeyAndCreatesNoFile()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Program.BuildApp(["--environment", "Testing"]));

        Assert.Contains("Storage:DatabasePath", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(folder));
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
}
