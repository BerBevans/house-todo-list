namespace HouseTodoList.Core;

/// <summary>Someone allowed into one house. The email is trimmed and lower-case (ADR 0007).</summary>
public sealed record Member(MemberId Id, HouseId HouseId, string Email, MemberRole Role)
{
    /// <summary>Trims an email and lower-cases it, so emails compare without regard to case.</summary>
    public static string NormaliseEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return string.Concat(email.Trim().Select(char.ToLowerInvariant));
    }
}
