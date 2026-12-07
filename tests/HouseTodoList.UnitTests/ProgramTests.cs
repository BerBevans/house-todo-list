using System.Net;
using HouseTodoList.Core;
using Microsoft.AspNetCore.Builder;
using HouseTodoList.Web;
using Microsoft.Extensions.DependencyInjection;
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
}
