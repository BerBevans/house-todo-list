using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.IntegrationTests;

public sealed class MemberStorageTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("house-todo-list-").FullName;
    private readonly ServiceProvider provider;
    private readonly HouseId houseId;

    public MemberStorageTests()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddStorage(Path.Combine(folder, "house-todo.db"));
        provider = services.BuildServiceProvider();
        provider.MigrateAndSeedStorage();
        using var scope = provider.CreateScope();
        houseId = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>().Houses.Single().Id;
    }

    public void Dispose()
    {
        provider.Dispose();
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task AMemberIsStoredAndFoundByEmailIgnoringCase()
    {
        var added = new Member(MemberId.New(), houseId, "Alex@Example.com", MemberRole.Owner);

        var found = await RunAsync(async (_, members) =>
        {
            await members.AddAsync(added).ConfigureAwait(false);
            return await members.FindByEmailAsync(houseId, "ALEX@EXAMPLE.COM").ConfigureAwait(false);
        }).ConfigureAwait(true);

        Assert.Equal(added with { Email = "alex@example.com" }, found);
    }

    [Fact]
    public async Task TheSameEmailCannotBeStoredTwiceForOneHouseEvenInAnotherCase()
    {
        await RunAsync(async (db, _) =>
        {
            db.Members.Add(new Member(MemberId.New(), houseId, "alex@example.com", MemberRole.Owner));
            db.Members.Add(new Member(MemberId.New(), houseId, "ALEX@example.com", MemberRole.Helper));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync()).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
    }

    [Fact]
    public async Task AMemberOfAnotherHouseIsNeverReturned()
    {
        var otherHouse = HouseId.New();

        var (found, ownFound, listed, ownListed) = await RunAsync(async (db, members) =>
        {
            db.Houses.Add(new House(otherHouse, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await members.AddAsync(new Member(MemberId.New(), houseId, "alex@example.com", MemberRole.Owner)).ConfigureAwait(false);
            await members.AddAsync(new Member(MemberId.New(), otherHouse, "pat@example.com", MemberRole.Helper)).ConfigureAwait(false);
            return (
                await members.FindByEmailAsync(otherHouse, "alex@example.com").ConfigureAwait(false),
                await members.FindByEmailAsync(houseId, "alex@example.com").ConfigureAwait(false),
                await members.ListAsync(otherHouse).ConfigureAwait(false),
                await members.ListAsync(houseId).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Null(found);
        Assert.NotNull(ownFound);
        Assert.Equal(["pat@example.com"], listed.Select(m => m.Email));
        Assert.Equal(["alex@example.com"], ownListed.Select(m => m.Email));
    }

    [Fact]
    public async Task AMemberOfAHouseThatDoesNotExistCannotBeStored()
    {
        await RunAsync(async (_, members) =>
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => members.AddAsync(new Member(MemberId.New(), HouseId.New(), "alex@example.com", MemberRole.Owner))).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(true);
    }

    [Fact]
    public async Task TheRoleIsStoredAsText()
    {
        var role = await RunAsync(async (db, members) =>
        {
            await members.AddAsync(new Member(MemberId.New(), houseId, "sam@example.com", MemberRole.Helper)).ConfigureAwait(false);
            return await db.Database.SqlQueryRaw<string>("SELECT Role AS Value FROM Members").SingleAsync().ConfigureAwait(false);
        }).ConfigureAwait(true);

        Assert.Equal("Helper", role);
    }

    private async Task<T> RunAsync<T>(Func<HouseTodoListDbContext, IMemberRepository, Task<T>> action)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        return await action(db, scope.ServiceProvider.GetRequiredService<IMemberRepository>()).ConfigureAwait(false);
    }
}
