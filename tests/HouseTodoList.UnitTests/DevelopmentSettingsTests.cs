using System.Net;
using System.Text.Json;
using HouseTodoList.LocalIssuer;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;

namespace HouseTodoList.UnitTests;

public sealed class DevelopmentSettingsTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;

    private string[] DevelopmentArguments =>
    [
        "--environment", "Development",
        "--contentRoot", SourceTree.WebProject,
        "--urls", "http://127.0.0.1:0",
        $"--Storage:DatabasePath={Path.Combine(folder, "house-todo.db")}",
    ];

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task DevelopmentSettingsPointTheAppAtTheLocalStubIssuer()
    {
        await using var app = Program.BuildApp(DevelopmentArguments);

        Assert.Equal(LocalIssuerApp.DefaultIssuer, app.Configuration[AccessAuthentication.IssuerKey]);
        Assert.Equal(LocalIssuerApp.DefaultAudience, app.Configuration[AccessAuthentication.AudienceKey]);
        Assert.Equal($"{LocalIssuerApp.DefaultHttpsUrl}{LocalIssuerApp.KeysPath}", app.Configuration[AccessAuthentication.KeysUrlKey]);
    }

    [Fact]
    public async Task TheDevelopmentLaunchProfileStartsTheAppWhereTheStubForwardsTo()
    {
        var path = Path.Combine(SourceTree.WebProject, "Properties", "launchSettings.json");
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path));

        var profiles = document.RootElement.GetProperty("profiles").EnumerateObject().Select(p => p.Value).ToList();

        Assert.Contains(
            profiles,
            profile => profile.GetProperty("environmentVariables").GetProperty("ASPNETCORE_ENVIRONMENT").GetString() == "Development"
                && profile.GetProperty("applicationUrl").GetString() == LocalIssuerApp.DefaultAppUrl);
    }

    [Fact]
    public async Task TheAppWithDevelopmentSettingsAnswersItsHealthCheckAndCreatesItsDatabaseWhereItWasTold()
    {
        var databasePath = Path.Combine(folder, "house-todo.db");
        Assert.False(File.Exists(databasePath));
        await using var app = Program.BuildApp(DevelopmentArguments);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync(new Uri(Program.HealthPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(File.Exists(databasePath));
    }
}
