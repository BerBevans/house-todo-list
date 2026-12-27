using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Web;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HouseTodoList.UnitTests;

/// <summary>Test-only pages with a form, and their post handlers, that a test maps onto the real app.</summary>
internal static partial class TestForms
{
    internal const string FormPath = "/test-form";
    internal const string FormWithoutTokenPath = "/test-form-without-token";
    internal const string RedirectingFormPath = "/test-form-redirecting";
    internal const string MissingFormPath = "/test-form-missing";
    internal const string TokenField = "__RequestVerificationToken";

    [GeneratedRegex(""""<input[^>]*\bname="__RequestVerificationToken"[^>]*\bvalue="([^"]*)"""", RegexOptions.IgnoreCase)]
    private static partial Regex TokenInput();

    [GeneratedRegex(""""<(?:input|textarea|select)\b[^>]*?\bname="([^"]*)"""", RegexOptions.IgnoreCase)]
    private static partial Regex FieldName();

    [GeneratedRegex(""""<form\b[^>]*?\baction="([^"]*)"[^>]*>(.*?)</form>"""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Form();

    // The name is the aria-label when there is one, and the button's text otherwise.
    [GeneratedRegex(""""<button\b(?:[^>]*?\baria-label="(?<name>[^"]*)"[^>]*>|(?![^>]*\baria-label=)[^>]*>(?<name>[^<]*)</button>)"""", RegexOptions.IgnoreCase)]
    private static partial Regex ButtonName();

    [GeneratedRegex(""""<input\b(?=[^>]*\btype="hidden")(?=[^>]*\bname="([^"]*)")(?=[^>]*\bvalue="([^"]*)")[^>]*>"""", RegexOptions.IgnoreCase)]
    private static partial Regex HiddenInput();

    /// <summary>The action and hidden fields of each form holding a button with this accessible name, from the top of the page.</summary>
    internal static IReadOnlyList<(string Action, IReadOnlyList<KeyValuePair<string, string>> Hidden)> FormsWithButton(string html, string buttonName) =>
        [.. Form().Matches(html)
            .Where(form => ButtonName().Matches(form.Groups[2].Value).Any(button => WebUtility.HtmlDecode(button.Groups["name"].Value) == buttonName))
            .Select(form => (
                WebUtility.HtmlDecode(form.Groups[1].Value),
                (IReadOnlyList<KeyValuePair<string, string>>)[.. HiddenInput().Matches(form.Groups[2].Value)
                    .Select(input => new KeyValuePair<string, string>(WebUtility.HtmlDecode(input.Groups[1].Value), WebUtility.HtmlDecode(input.Groups[2].Value)))]))];

    /// <summary>
    /// Maps the three forms, and a page that answers 404 with a post handler of its own. Each form's page sets the anti-forgery
    /// cookie as the framework does, except the one without a token.
    /// Each post handler answers 400 when <see cref="IAntiforgery.IsRequestValidAsync"/> says no, because ValidateRequestAsync throws.
    /// A request is logged as its method, its path, the sign-in header it carried and the anti-forgery token it showed or posted, if any.
    /// </summary>
    internal static void Map(IEndpointRouteBuilder app, List<string>? log)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapGet(FormPath, (HttpContext context, IAntiforgery antiforgery) => Page(context, antiforgery, log, withToken: true));
        app.MapGet(RedirectingFormPath, (HttpContext context, IAntiforgery antiforgery) => Page(context, antiforgery, log, withToken: true));
        app.MapGet(FormWithoutTokenPath, (HttpContext context, IAntiforgery antiforgery) => Page(context, antiforgery, log, withToken: false));
        app.MapGet(MissingFormPath, (HttpContext context) =>
        {
            log?.Add($"GET {context.Request.Path.Value} {Header(context)}");
            return Results.NotFound();
        });
        app.MapPost(MissingFormPath, (HttpContext context, IAntiforgery antiforgery) => Post(context, antiforgery, log, redirect: false));
        app.MapPost(FormPath, (HttpContext context, IAntiforgery antiforgery) => Post(context, antiforgery, log, redirect: false));
        app.MapPost(FormWithoutTokenPath, (HttpContext context, IAntiforgery antiforgery) => Post(context, antiforgery, log, redirect: false));
        app.MapPost(RedirectingFormPath, (HttpContext context, IAntiforgery antiforgery) => Post(context, antiforgery, log, redirect: true));
    }

    /// <summary>Maps the same pages without logging requests.</summary>
    internal static void Map(IEndpointRouteBuilder app) => Map(app, null);

    /// <summary>The anti-forgery token in the form's hidden input. A page with none fails the calling test.</summary>
    internal static string TokenIn(string html)
    {
        var match = TokenInput().Match(html);
        if (!match.Success)
        {
            Assert.Fail("The form has no anti-forgery token.");
        }

        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>The names of the inputs, text areas and selects in the page's markup.</summary>
    internal static IReadOnlyList<string> FieldNamesIn(string html) =>
        [.. FieldName().Matches(html).Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))];

    private static IResult Page(HttpContext context, IAntiforgery antiforgery, List<string>? log, bool withToken)
    {
        var path = context.Request.Path.Value;
        if (!withToken)
        {
            log?.Add($"GET {path} {Header(context)}");
            return Results.Content($"<form method=\"post\" action=\"{path}\"><input name=\"Title\"></form>", "text/html");
        }

        var tokens = antiforgery.GetAndStoreTokens(context);
        log?.Add($"GET {path} {Header(context)} {tokens.RequestToken}");
        return Results.Content(
            $"<form method=\"post\" action=\"{path}\"><input name=\"Title\"><input name=\"{TokenField}\" type=\"hidden\" value=\"{tokens.RequestToken}\"></form>",
            "text/html");
    }

    private static async Task<IResult> Post(HttpContext context, IAntiforgery antiforgery, List<string>? log, bool redirect)
    {
        var posted = context.Request.HasFormContentType ? (await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false))[TokenField].ToString() : "";
        log?.Add($"POST {context.Request.Path.Value} {Header(context)} {posted}");
        if (!await antiforgery.IsRequestValidAsync(context).ConfigureAwait(false))
        {
            return Results.BadRequest();
        }

        return redirect ? Results.Redirect("/") : Results.Text((await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false))["Title"].ToString());
    }

    private static string Header(HttpContext context) => context.Request.Headers[AccessAuthentication.TokenHeader].ToString();
}
