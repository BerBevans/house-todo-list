using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class AddJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeJobRepository jobs = new();
    private readonly HouseId houseId = HouseId.New();

    [Fact]
    public async Task ATitleMakesAJobOfTheHouseCreatedAtTheClocksTime()
    {
        var result = await AddAsync("Fix the leaking tap");

        var stored = Assert.Single(await jobs.ListAsync(houseId));
        Assert.Equal(AddJobProblem.None, result.Problem);
        Assert.Equal(stored, result.Job);
        Assert.Equal(("Fix the leaking tap", houseId, Now), (stored.Title, stored.HouseId, stored.Created));
        Assert.NotEqual(default, stored.Id);
    }

    [Fact]
    public async Task TheTitleIsTrimmed()
    {
        await AddAsync("  Clear gutters  ");

        Assert.Equal("Clear gutters", Assert.Single(await jobs.ListAsync(houseId)).Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task AnEmptyTitleIsRefusedAndNothingIsStored(string? title)
    {
        var result = await AddAsync(title);

        Assert.Equal(AddJobProblem.TitleEmpty, result.Problem);
        Assert.Null(result.Job);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ATitleOf201CharactersIsRefusedAndNothingIsStored()
    {
        var result = await AddAsync(new string('a', Job.TitleMaxLength + 1));

        Assert.Equal(AddJobProblem.TitleTooLong, result.Problem);
        Assert.Null(result.Job);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ATitleOf200CharactersIsAdded()
    {
        var title = new string('a', Job.TitleMaxLength);

        var result = await AddAsync(title);

        Assert.Equal(AddJobProblem.None, result.Problem);
        Assert.Equal(title, Assert.Single(await jobs.ListAsync(houseId)).Title);
    }

    [Fact]
    public async Task TheLengthIsCountedAfterTrimming()
    {
        var title = new string('a', Job.TitleMaxLength);

        var result = await AddAsync($"  {title}  ");

        Assert.Equal(AddJobProblem.None, result.Problem);
        Assert.Equal(title, Assert.Single(await jobs.ListAsync(houseId)).Title);
    }

    private Task<AddJobResult> AddAsync(string? title) =>
        new AddJob(jobs, new FixedClock(Now)).AddAsync(houseId, title);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
