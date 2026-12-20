using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HouseTodoList.TestIssuer;

/// <summary>
/// Stands in for Cloudflare Access: it holds a test key, publishes the key set the app fetches and signs
/// tokens for any email. Every instance has its own key but the same key id, so a token from another
/// instance names a published key it was not signed with.
/// </summary>
public sealed class StubIssuer : IDisposable
{
    private const string KeyId = "test-key";

    private readonly RSA key = RSA.Create(2048);

    /// <summary>The JSON Web Key Set, as the keys URL serves it.</summary>
    public string KeySetJson
    {
        get
        {
            var parameters = key.ExportParameters(includePrivateParameters: false);
            return JsonSerializer.Serialize(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA",
                        use = "sig",
                        alg = SecurityAlgorithms.RsaSha256,
                        kid = KeyId,
                        n = Base64UrlEncoder.Encode(parameters.Modulus),
                        e = Base64UrlEncoder.Encode(parameters.Exponent),
                    },
                },
            });
        }
    }

    /// <summary>
    /// Signs a token. An email gives an email claim and a subject claim derived from the email alone, so the
    /// same email always has the same subject. A null email gives no email and no subject, as a service token
    /// has, and a null start or expiry leaves that claim out.
    /// </summary>
    public string CreateToken(string issuer, string audience, string? email, DateTimeOffset? notBefore, DateTimeOffset? expires)
    {
        var claims = new Dictionary<string, object>();
        if (email is not null)
        {
            claims["email"] = email;
            claims["sub"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)));
        }

        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = notBefore?.UtcDateTime,
            Expires = expires?.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key) { KeyId = KeyId }, SecurityAlgorithms.RsaSha256),
        });
    }

    public void Dispose() => key.Dispose();
}
