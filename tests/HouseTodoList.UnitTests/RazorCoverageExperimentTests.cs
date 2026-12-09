using System.Net;

namespace HouseTodoList.UnitTests;

public class RazorCoverageExperimentTests
{
    [Fact]
    public async Task TheHomePageShowsTheSignedInEmail()
    {
        using var app = await AccessApp.StartAsync([.. AccessApp.Settings(), "--applicationName=HouseTodoList.Web"]);

        using var response = await app.SendWithTokenAsync("/", app.Token());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Signed in as owner1@example.com", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
