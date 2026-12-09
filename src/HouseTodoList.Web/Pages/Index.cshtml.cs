using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HouseTodoList.Web.Pages;

/// <summary>Coverage experiment only; never merged.</summary>
internal sealed class IndexModel : PageModel
{
    /// <summary>The signed-in user's email.</summary>
    public string? Email { get; private set; }

    /// <summary>Reads the email claim.</summary>
    public void OnGet() => Email = User.FindFirst("email")?.Value;
}
