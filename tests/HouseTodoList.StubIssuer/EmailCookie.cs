using System.Net.Mail;

namespace HouseTodoList.LocalIssuer;

/// <summary>The cookie that remembers the email chosen at the stub, and the one rule for what counts as an email.</summary>
internal static class EmailCookie
{
    internal const string Name = "stub-email";

    /// <summary>An email is valid when it parses as a bare address, is the same text as parsed, and holds no whitespace.</summary>
    internal static bool IsValid(string? email) =>
        !string.IsNullOrEmpty(email)
        && !email.Any(char.IsWhiteSpace)
        && MailAddress.TryCreate(email, out var address)
        && address.Address == email;

    /// <summary>The chosen email, or null when the request has no cookie or its value isn't a valid email.</summary>
    internal static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var value = request.Cookies[Name];
        return IsValid(value) ? value : null;
    }

    internal static void Write(HttpResponse response, string email)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Append(Name, email, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = false });
    }
}
