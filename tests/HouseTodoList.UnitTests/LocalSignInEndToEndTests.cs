using System.Net;

namespace HouseTodoList.UnitTests;

public sealed class LocalSignInEndToEndTests
{
    private const string Member = "owner1@example.com";

    private static readonly string[] OwnerOnly = ["--Members:0:Email=owner1@example.com", "--Members:0:Role=Owner"];

    [Fact]
    public async Task AMemberSignedInAtTheStubSeesTheHomePageWithKeysFetchedOverHttps()
    {
        using var host = await SignInApp.StartWithHttpsKeysAsync(OwnerOnly);
        var cookie = await host.SignInAsync(Member);

        using var response = await host.GetThroughTheStubAsync("/", cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("House Todo List", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/not-invited")]
    public async Task SomeoneWhoIsNotAMemberGetsTheHoldingPageThroughTheStub(string path)
    {
        using var host = await SignInApp.StartWithHttpsKeysAsync(OwnerOnly);
        var cookie = await host.SignInAsync("stranger@example.com");

        using var response = await host.GetThroughTheStubAsync(path, cookie);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Not invited yet", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAppRefusesAMemberWhenItsKeysAreOnlyOfferedOverPlainHttp()
    {
        using var host = await SignInApp.StartWithPlainKeysAsync(OwnerOnly);
        var cookie = await host.SignInAsync(Member);

        using var response = await host.GetThroughTheStubAsync("/", cookie);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheHealthCheckAnswersWithoutSigningIn()
    {
        using var host = await SignInApp.StartWithPlainKeysAsync();

        using var response = await host.GetDirectlyAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
