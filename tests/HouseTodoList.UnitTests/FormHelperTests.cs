using System.Net;
using HouseTodoList.Core;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.UnitTests;

public sealed class FormHelperTests
{
    private static readonly KeyValuePair<string, string>[] Title = [new("Title", "Fix the gutter")];

    [Fact]
    public async Task AFormPostedWithThePagesOwnTokenIsAccepted()
    {
        using var app = await AccessApp.StartAsync(TestForms.Map, [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        using var response = await app.SubmitFormAsync(TestForms.FormPath, Title);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Fix the gutter", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TheHelperSendsTheSignInTokenItWasGivenAndThePagesAntiForgeryToken()
    {
        var log = new List<string>();
        using var app = await AccessApp.StartAsync(web => TestForms.Map(web, log), [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);
        var token = app.Token(lifetime: TimeSpan.FromHours(2));

        Assert.NotEqual(app.Token(), token);

        using var response = await app.SubmitFormAsync(TestForms.FormPath, Title, token);

        var get = log[0].Split(' ');
        var post = log[1].Split(' ');
        Assert.Equal(2, log.Count);
        Assert.Equal(("GET", token), (get[0], get[2]));
        Assert.Equal(("POST", token), (post[0], post[2]));
        Assert.Equal(get[3], post[3]);
        Assert.NotEmpty(post[3]);
    }

    [Fact]
    public async Task APostWithoutTheAntiForgeryTokenIsRefusedWithA400()
    {
        using var app = await AccessApp.StartAsync(TestForms.Map, [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        using var page = await app.SendWithTokenAsync(TestForms.FormPath, app.Token());
        using var body = new FormUrlEncodedContent(Title);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains(page.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(TestForms.FormPath, UriKind.Relative)) { Content = body };
        request.Headers.Add(AccessAuthentication.TokenHeader, app.Token());
        using var response = await app.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AFormWhosePageAnswers404FailsTheTestAndMakesNoPost()
    {
        var log = new List<string>();
        using var app = await AccessApp.StartAsync(web => TestForms.Map(web, log), [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => app.SubmitFormAsync(TestForms.MissingFormPath, Title));

        Assert.Contains("/test-form-missing", failure.Message, StringComparison.Ordinal);
        Assert.Contains("404", failure.Message, StringComparison.Ordinal);
        Assert.Equal(["GET"], log.Select(entry => entry.Split(' ')[0]));
    }

    [Fact]
    public async Task APageWhoseFormHasNoAntiForgeryTokenFailsTheTestAndMakesNoPost()
    {
        var log = new List<string>();
        using var app = await AccessApp.StartAsync(web => TestForms.Map(web, log), [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => app.SubmitFormAsync(TestForms.FormWithoutTokenPath, Title));

        Assert.Contains("no anti-forgery token", failure.Message, StringComparison.Ordinal);
        Assert.Equal(["GET"], log.Select(entry => entry.Split(' ')[0]));
    }

    [Fact]
    public async Task AFieldTheFormDoesNotHaveFailsTheTestAndMakesNoPost()
    {
        var log = new List<string>();
        using var app = await AccessApp.StartAsync(web => TestForms.Map(web, log), [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => app.SubmitFormAsync(TestForms.FormPath, [new("Titel", "Fix the gutter")]));

        Assert.Contains("Titel", failure.Message, StringComparison.Ordinal);
        Assert.Contains(TestForms.FormPath, failure.Message, StringComparison.Ordinal);
        Assert.Equal(["GET"], log.Select(entry => entry.Split(' ')[0]));
    }

    [Fact]
    public async Task ARedirectAfterThePostIsReturnedNotFollowed()
    {
        using var app = await AccessApp.StartAsync(TestForms.Map, [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        using var response = await app.SubmitFormAsync(TestForms.RedirectingFormPath, Title);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task TheCookieThePageSetsIsSentBackWithThePost()
    {
        using var app = await AccessApp.StartAsync(TestForms.Map, [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        using var page = await app.SendWithTokenAsync(TestForms.FormPath, app.Token());
        using var response = await app.SubmitFormAsync(TestForms.FormPath, Title);

        Assert.Contains(page.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ATestCanReplaceTheJobRepositoryWithAFake()
    {
        var fake = new FakeJobRepository();
        using var app = await AccessApp.StartWithServicesAsync(
            services => services.AddSingleton<IJobRepository>(fake),
            web => web.MapGet("/test-repository", (IJobRepository repository) => ReferenceEquals(repository, fake)),
            [.. AccessApp.Settings(), .. AccessApp.OwnerSettings]);

        using var response = await app.SendWithTokenAsync("/test-repository", app.Token());

        Assert.Equal("true", await response.Content.ReadAsStringAsync());
    }
}
