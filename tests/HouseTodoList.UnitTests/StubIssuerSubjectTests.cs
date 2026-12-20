using HouseTodoList.TestIssuer;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HouseTodoList.UnitTests;

public sealed class StubIssuerSubjectTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ATokenForAnEmailHasASubjectThatIsStableForThatEmailAndDifferentForAnother()
    {
        using var issuer = new StubIssuer();

        var first = Subject(issuer.CreateToken("issuer", "audience", "owner1@example.com", Start, Start.AddMinutes(5)));
        var later = Subject(issuer.CreateToken("issuer", "audience", "owner1@example.com", Start.AddHours(1), Start.AddHours(2)));
        var other = Subject(issuer.CreateToken("issuer", "audience", "owner2@example.com", Start, Start.AddMinutes(5)));

        Assert.NotEmpty(first);
        Assert.Equal(first, later);
        Assert.NotEmpty(other);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void ATokenWithNoEmailHasNeitherASubjectNorAnEmail()
    {
        using var issuer = new StubIssuer();

        var token = new JsonWebToken(issuer.CreateToken("issuer", "audience", null, Start, Start.AddMinutes(5)));

        Assert.False(token.TryGetClaim("sub", out _));
        Assert.False(token.TryGetClaim("email", out _));
    }

    private static string Subject(string token) => new JsonWebToken(token).GetClaim("sub").Value;
}
