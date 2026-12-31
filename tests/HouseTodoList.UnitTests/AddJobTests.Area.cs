using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed partial class AddJobTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task NoPostedAreaMeansTheWholeHouse(string? posted)
    {
        await AddArea(houseId, "Garden");

        var result = await AddWithArea(houseId, posted);

        Assert.Empty(result.Problems);
        Assert.Null(Assert.Single(await jobs.ListAsync(houseId)).AreaId);
    }

    [Fact]
    public async Task AHouseCanAddAJobInItsOwnAreaButNotInAnothersArea()
    {
        var otherHouseId = HouseId.New();
        var own = await AddArea(houseId, "Garden");
        var others = await AddArea(otherHouseId, "Shed");

        var refused = await AddWithArea(houseId, others.Id.Value.ToString());
        var storedAfterRefusal = await jobs.ListAsync(houseId);
        var added = await AddWithArea(houseId, own.Id.Value.ToString());

        Assert.Equal([JobProblem.AreaInvalid], refused.Problems);
        Assert.Null(refused.Job);
        Assert.Empty(storedAfterRefusal);
        Assert.Empty(added.Problems);
        Assert.Equal(own.Id, Assert.Single(await jobs.ListAsync(houseId)).AreaId);
        Assert.Empty(await jobs.ListAsync(otherHouseId));
    }

    [Fact]
    public async Task ARefusedAreaIsReportedAfterTheOtherProblems()
    {
        var result = await new AddJob(jobs, areas, new FixedClock(Now))
            .AddAsync(houseId, "", new string('d', Job.DescriptionMaxLength + 1), "Urgent", "nonsense");

        Assert.Equal([JobProblem.TitleEmpty, JobProblem.DescriptionTooLong, JobProblem.PriorityInvalid, JobProblem.AreaInvalid], result.Problems);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    private Task<AddJobResult> AddWithArea(HouseId house, string? area) =>
        new AddJob(jobs, areas, new FixedClock(Now)).AddAsync(house, "Fix gutter", null, null, area);

    private async Task<Area> AddArea(HouseId house, string name)
    {
        var area = new Area(AreaId.New(), house, name);
        await areas.AddAsync(area).ConfigureAwait(false);
        return area;
    }
}
