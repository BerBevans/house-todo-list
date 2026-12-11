using HouseTodoList.TestIssuer;

namespace HouseTodoList.LocalIssuer;

/// <summary>Signs tokens for any email with the stub's one key, for the issuer and audience the app is set to trust.</summary>
internal sealed class TokenSigner(StubIssuer issuer, string tokenIssuer, string audience, TimeProvider time)
{
    /// <summary>How long a token lasts after it is issued.</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    internal string Sign(string email)
    {
        var now = time.GetUtcNow();
        return issuer.CreateToken(tokenIssuer, audience, email, now, now + Lifetime);
    }
}
