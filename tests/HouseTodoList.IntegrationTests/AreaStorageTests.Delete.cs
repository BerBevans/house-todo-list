using HouseTodoList.Adapters;
using HouseTodoList.Core;
using Microsoft.Extensions.DependencyInjection;

namespace HouseTodoList.IntegrationTests;

public sealed partial class AreaStorageTests
{
    [Fact]
    public async Task ADeletedAreasOpenAndDoneJobsStayWithNoAreaAndOtherJobsAreUnchanged()
    {
        var houseB = HouseId.New();
        var garden = new Area(AreaId.New(), houseId, "Garden");
        var kitchen = new Area(AreaId.New(), houseId, "Kitchen");
        var theirGarden = new Area(AreaId.New(), houseB, "Garden");
        var created = DateTimeOffset.UnixEpoch;
        var open = new Job(JobId.New(), houseId, "open", created, "note open", Priority: JobPriority.High, AreaId: garden.Id);
        var done = new Job(JobId.New(), houseId, "done", created.AddHours(1), "note done", Done: true, Priority: JobPriority.High, AreaId: garden.Id);
        var inKitchen = new Job(JobId.New(), houseId, "in kitchen", created.AddHours(2), Priority: JobPriority.Low, AreaId: kitchen.Id);
        var nowhere = new Job(JobId.New(), houseId, "nowhere", created.AddHours(3), Priority: JobPriority.Low);
        var theirs = new Job(JobId.New(), houseB, "theirs", created, AreaId: theirGarden.Id);
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HouseTodoListDbContext>();
        var areas = scope.ServiceProvider.GetRequiredService<IAreaRepository>();
        var jobs = scope.ServiceProvider.GetRequiredService<IJobRepository>();
        db.Houses.Add(new House(houseB, "Next door"));
        await db.SaveChangesAsync().ConfigureAwait(true);
        foreach (var area in new[] { garden, kitchen, theirGarden })
        {
            await areas.AddAsync(area).ConfigureAwait(true);
        }

        foreach (var job in new[] { open, done, inKitchen, nowhere, theirs })
        {
            await jobs.AddAsync(job).ConfigureAwait(true);
        }

        var deleted = await RunAsync((_, fresh) => fresh.DeleteAsync(houseId, garden.Id)).ConfigureAwait(true);

        using var after = provider.CreateScope();
        var stored = after.ServiceProvider.GetRequiredService<IJobRepository>();
        Assert.True(deleted);
        Assert.Equal([open with { AreaId = null }, done with { AreaId = null }, inKitchen, nowhere], await stored.ListAsync(houseId).ConfigureAwait(true));
        Assert.Equal([theirs], await stored.ListAsync(houseB).ConfigureAwait(true));
    }

    [Fact]
    public async Task ADeleteStaysInsideItsHouseAndRemovesOnlyTheAreaAskedFor()
    {
        var houseB = HouseId.New();
        var ours = new Area(AreaId.New(), houseId, "Shed");
        var first = new Area(AreaId.New(), houseB, "Attic");
        var second = new Area(AreaId.New(), houseB, "Garden");
        await RunAsync(async (db, areas) =>
        {
            db.Houses.Add(new House(houseB, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            await areas.AddAsync(ours).ConfigureAwait(false);
            await areas.AddAsync(first).ConfigureAwait(false);
            return await areas.AddAsync(second).ConfigureAwait(false);
        }).ConfigureAwait(true);

        var notOurs = await RunAsync((_, areas) => areas.DeleteAsync(houseId, first.Id)).ConfigureAwait(true);
        var afterNotOurs = await RunAsync((_, areas) => areas.ListAsync(houseB)).ConfigureAwait(true);
        var oursAfterNotOurs = await RunAsync((_, areas) => areas.ListAsync(houseId)).ConfigureAwait(true);
        var theirOwn = await RunAsync((_, areas) => areas.DeleteAsync(houseB, first.Id)).ConfigureAwait(true);

        Assert.False(notOurs);
        Assert.Equal([first, second], afterNotOurs);
        Assert.Equal([ours], oursAfterNotOurs);
        Assert.True(theirOwn);
        Assert.Equal([second], await RunAsync((_, areas) => areas.ListAsync(houseB)).ConfigureAwait(true));
        Assert.Equal([ours], await RunAsync((_, areas) => areas.ListAsync(houseId)).ConfigureAwait(true));
    }
}
