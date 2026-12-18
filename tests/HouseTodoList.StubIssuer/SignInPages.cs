using System.Net;

namespace HouseTodoList.LocalIssuer;

/// <summary>The stub's pages and the endpoints that choose and switch the signed-in email. No page issues or shows a token.</summary>
internal static class SignInPages
{
    private const string SignInPath = "/sign-in";
    private const string SwitchPath = "/switch";

    internal static void Map(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapGet(SwitchPath, Picker);
        app.MapPost(SignInPath, (Delegate)SignInAsync);
    }

    /// <summary>The page with the sign-in form and no error, which the catch-all answers to every request when nobody is signed in.</summary>
    internal static IResult Picker() => Page(Form(null));

    private static async Task<IResult> SignInAsync(HttpContext context)
    {
        if (!context.Request.HasFormContentType)
        {
            return Results.BadRequest();
        }

        IFormCollection form;
        try
        {
            form = await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return Results.BadRequest();
        }

        var email = form["email"].ToString().Trim();
        if (!EmailCookie.IsValid(email))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page(Form("That email is not valid."));
        }

        EmailCookie.Write(context.Response, email);
        context.Response.StatusCode = StatusCodes.Status303SeeOther;
        context.Response.Headers.Location = "/";
        return Results.Empty;
    }

    private static string Form(string? error) =>
        (error is null ? string.Empty : $"<p>{WebUtility.HtmlEncode(error)}</p>")
        + $"<form method=\"post\" action=\"{SignInPath}\"><input type=\"text\" name=\"email\"><button type=\"submit\">Sign in</button></form>";

    private static IResult Page(string body) =>
        Results.Content($"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Stub issuer</title></head><body>{body}</body></html>", "text/html");
}
