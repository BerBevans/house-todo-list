using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class HouseMembershipTests
{
    private static readonly House TheHouse = new(HouseId.New(), "The house");

    private readonly FakeMemberRepository members = new();

    [Fact]
    public async Task AMembersEmailFindsTheMemberWithTheirHouseAndRole()
    {
        var alex = AddMember(TheHouse.Id, "alex@example.com", MemberRole.Owner);

        var found = await FindMember("alex@example.com");

        Assert.NotNull(found);
        Assert.Equal(alex, found);
        Assert.Equal(TheHouse.Id, found.HouseId);
        Assert.Equal(MemberRole.Owner, found.Role);
    }

    [Theory]
    [InlineData("  Alex@Example.COM ")]
    [InlineData("ALEX@EXAMPLE.COM")]
    [InlineData(" alex@example.com")]
    public async Task CaseAndPaddingDoNotMatter(string email)
    {
        var alex = AddMember(TheHouse.Id, "alex@example.com", MemberRole.Owner);

        Assert.Equal(alex, await FindMember(email));
    }

    [Fact]
    public async Task AStrangerGetsNothing()
    {
        AddMember(TheHouse.Id, "alex@example.com", MemberRole.Owner);

        Assert.Null(await FindMember("stranger@example.com"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ABlankEmailGetsNothing(string email)
    {
        AddMember(TheHouse.Id, "alex@example.com", MemberRole.Owner);

        Assert.Null(await FindMember(email));
    }

    [Fact]
    public async Task AMemberOfAnotherHouseGetsNothing()
    {
        AddMember(HouseId.New(), "alex@example.com", MemberRole.Owner);

        Assert.Null(await FindMember("alex@example.com"));
    }

    [Fact]
    public async Task ANullEmailIsAProgrammingError()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => FindMember(null!));
    }

    private Task<Member?> FindMember(string email) =>
        new HouseMembership(new FakeHouseRepository(), members).FindMemberAsync(email);

    private Member AddMember(HouseId houseId, string email, MemberRole role)
    {
        var member = new Member(MemberId.New(), houseId, email, role);
        members.Stored.Add(member);
        return member;
    }

    private sealed class FakeHouseRepository : IHouseRepository
    {
        public Task<House> GetHouseAsync(CancellationToken cancellationToken = default) => Task.FromResult(TheHouse);
    }

    private sealed class FakeMemberRepository : IMemberRepository
    {
        public List<Member> Stored { get; } = [];

        public Task AddAsync(Member member, CancellationToken cancellationToken = default)
        {
            Stored.Add(member);
            return Task.CompletedTask;
        }

        public Task<Member?> FindByEmailAsync(HouseId houseId, string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.Find(m => m.HouseId == houseId && string.Equals(m.Email, email, StringComparison.Ordinal)));

        public Task<IReadOnlyList<Member>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Member>>(Stored.FindAll(m => m.HouseId == houseId));
    }
}
