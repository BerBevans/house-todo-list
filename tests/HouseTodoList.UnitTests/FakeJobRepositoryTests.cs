using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class FakeJobRepositoryTests
{
    private static readonly HouseId HouseA = new(new Guid(1, 0, 0, new byte[8]));
    private static readonly HouseId HouseB = new(new Guid(2, 0, 0, new byte[8]));
    private static readonly DateTimeOffset Nine = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ten = Nine.AddHours(1);

    [Fact]
    public async Task TheFakeListsOnlyTheGivenHousesJobs()
    {
        var fake = new FakeJobRepository();
        var inA = Job(HouseA, "In A", Nine);
        await fake.AddAsync(inA);
        await fake.AddAsync(Job(HouseB, "In B", Nine));

        var listed = await fake.ListAsync(HouseA);

        Assert.Equal([inA], listed);
    }

    [Fact]
    public async Task TheFakeListsOldestFirstWithinAPriorityAndBreaksTiesByIdWithoutThrowing()
    {
        var fake = new FakeJobRepository();
        var tenLargerId = Job(HouseA, "Ten, larger ID", Ten, 9);
        var nine = Job(HouseA, "Nine", Nine, 5);
        var tenSmallerId = Job(HouseA, "Ten, smaller ID", Ten, 2);
        await fake.AddAsync(tenLargerId);
        await fake.AddAsync(nine);
        await fake.AddAsync(tenSmallerId);

        var listed = await fake.ListAsync(HouseA);

        Assert.Equal([nine, tenSmallerId, tenLargerId], listed);
    }

    [Fact]
    public async Task TheFakeListsByPriorityBeforeAge()
    {
        var fake = new FakeJobRepository();
        var low = Job(HouseA, "Low", Nine, 1) with { Priority = JobPriority.Low };
        var medium = Job(HouseA, "Medium", Nine, 2);
        var high = Job(HouseA, "High", Ten, 3) with { Priority = JobPriority.High };
        await fake.AddAsync(low);
        await fake.AddAsync(medium);
        await fake.AddAsync(high);

        var listed = await fake.ListAsync(HouseA);

        Assert.Equal([high, medium, low], listed);
    }

    [Fact]
    public async Task TheFakeStoresAddedJobs()
    {
        var fake = new FakeJobRepository();
        var job = Job(HouseA, "Added", Nine);

        await fake.AddAsync(job);
        var listed = await fake.ListAsync(HouseA);

        Assert.Equal([job], listed);
    }

    [Fact]
    public async Task AHouseWithNoJobsListsNothing()
    {
        var fake = new FakeJobRepository();
        await fake.AddAsync(Job(HouseA, "In A", Nine));

        var listed = await fake.ListAsync(HouseB);

        Assert.Empty(listed);
    }

    private static Job Job(HouseId house, string title, DateTimeOffset created, int id = 1) =>
        new(new JobId(new Guid(id, 0, 0, new byte[8])), house, title, created);
}
