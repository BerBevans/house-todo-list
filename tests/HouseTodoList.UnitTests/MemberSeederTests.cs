using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class MemberSeederTests
{
    private static readonly HouseId TheHouseId = HouseId.New();

    private readonly FakeMemberRepository members = new();

    [Fact]
    public async Task ConfiguredMembersAreStoredWithTheirRoles()
    {
        await Seed(Configured("alex@example.com", "Owner"), Configured("sam@example.com", "Helper"));

        Assert.Equal(
            [("alex@example.com", MemberRole.Owner), ("sam@example.com", MemberRole.Helper)],
            members.Stored.Select(m => (m.Email, m.Role)));
        Assert.All(members.Stored, m => Assert.Equal(TheHouseId, m.HouseId));
    }

    [Fact]
    public async Task EveryNewMemberGetsAnIdOfItsOwn()
    {
        await Seed(Configured("alex@example.com", "Owner"), Configured("sam@example.com", "Helper"));

        Assert.NotEqual(members.Stored[0].Id, members.Stored[1].Id);
        Assert.All(members.Stored, m => Assert.NotEqual(Guid.Empty, m.Id.Value));
    }

    [Fact]
    public void NewHouseIdsAreNeverEqual()
    {
        Assert.NotEqual(HouseId.New(), HouseId.New());
        Assert.NotEqual(MemberId.New(), MemberId.New());
    }

    [Fact]
    public async Task SeedingTwiceDoesNotDuplicateMembers()
    {
        await Seed(Configured("alex@example.com", "Owner"), Configured("sam@example.com", "Helper"));
        await Seed(Configured("alex@example.com", "Owner"), Configured("sam@example.com", "Helper"));

        Assert.Equal(2, members.Stored.Count);
    }

    [Fact]
    public async Task AMemberAddedToConfigurationIsAddedAndTheExistingOneIsKept()
    {
        await Seed(Configured("alex@example.com", "Owner"));
        var alex = members.Stored.Single();

        await Seed(Configured("alex@example.com", "Owner"), Configured("jo@example.com", "Owner"));

        Assert.Equal([alex.Id, members.Stored[1].Id], members.Stored.Select(m => m.Id));
        Assert.Equal("jo@example.com", members.Stored[1].Email);
    }

    [Fact]
    public async Task AMemberRemovedFromConfigurationStaysAndKeepsTheirRole()
    {
        await Seed(Configured("alex@example.com", "Owner"), Configured("sam@example.com", "Helper"));

        await Seed(Configured("alex@example.com", "Helper"));

        Assert.Equal(
            [("alex@example.com", MemberRole.Owner), ("sam@example.com", MemberRole.Helper)],
            members.Stored.Select(m => (m.Email, m.Role)));
    }

    [Fact]
    public async Task EmailsDifferingOnlyInCaseOrPaddingAreTheSameMember()
    {
        await Seed(Configured("alex@example.com", "Owner"));

        await Seed(Configured("  Alex@Example.com ", "Owner"));

        Assert.Equal("alex@example.com", Assert.Single(members.Stored).Email);
    }

    [Theory]
    [InlineData("owner", MemberRole.Owner)]
    [InlineData(" HELPER ", MemberRole.Helper)]
    public async Task RoleNamesAreMatchedWithoutRegardToCase(string role, MemberRole expected)
    {
        await Seed(Configured("alex@example.com", role));

        Assert.Equal(expected, Assert.Single(members.Stored).Role);
    }

    [Fact]
    public async Task AnEmailWithOneAtAndACharacterEitherSideIsAcceptedEvenWithoutADot()
    {
        await Seed(Configured("a@b", "Owner"));

        Assert.Equal("a@b", Assert.Single(members.Stored).Email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("alex")]
    [InlineData("@example.com")]
    [InlineData("alex@")]
    [InlineData("a@@b")]
    [InlineData("a@b@c")]
    public async Task AMalformedEmailIsRejectedAndNothingIsStored(string? email)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Seed(Configured("ok@example.com", "Owner"), Configured(email, "Owner")));

        Assert.Contains("Member 1", error.Message, StringComparison.Ordinal);
        Assert.Contains("email", error.Message, StringComparison.Ordinal);
        if (!string.IsNullOrWhiteSpace(email))
        {
            Assert.DoesNotContain(email, error.Message, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain("ok@example.com", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(members.Stored);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Boss")]
    [InlineData("0")]
    public async Task AnUnknownRoleIsRejectedAndNothingIsStored(string? role)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Seed(Configured("ok@example.com", "Owner"), Configured("alex@example.com", role)));

        Assert.Contains("Member 1", error.Message, StringComparison.Ordinal);
        Assert.Contains("role", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("alex@example.com", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(members.Stored);
    }

    [Fact]
    public async Task TheSameEmailTwiceIgnoringCaseIsRejectedAndNothingIsStored()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Seed(Configured("alex@example.com", "Owner"), Configured("ALEX@example.com", "Helper")));

        Assert.Contains("Members 0 and 1", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("alex@example.com", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(members.Stored);
    }

    private static ConfiguredMember Configured(string? email, string? role) => new(email, role);

    private Task Seed(params ConfiguredMember[] configured) => new MemberSeeder(members).SeedAsync(TheHouseId, configured);

    private sealed class FakeMemberRepository : IMemberRepository
    {
        public List<Member> Stored { get; } = [];

        public Task AddAsync(Member member, CancellationToken cancellationToken = default)
        {
            Stored.Add(member);
            return Task.CompletedTask;
        }

        public Task<Member?> FindByEmailAsync(HouseId houseId, string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.Find(m => m.HouseId == houseId && string.Equals(m.Email, email, StringComparison.OrdinalIgnoreCase)));

        public Task<IReadOnlyList<Member>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Member>>(Stored.FindAll(m => m.HouseId == houseId));
    }
}
