using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed partial class AddJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeJobRepository jobs = new();
    private readonly FakeAreaRepository areas = new();
    private readonly HouseId houseId = HouseId.New();

    [Fact]
    public async Task ATitleMakesAJobOfTheHouseCreatedAtTheClocksTime()
    {
        var result = await AddAsync("Fix the leaking tap");

        var stored = Assert.Single(await jobs.ListAsync(houseId));
        Assert.Empty(result.Problems);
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

        Assert.Equal([JobProblem.TitleEmpty], result.Problems);
        Assert.Null(result.Job);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ATitleOf201CharactersIsRefusedAndNothingIsStored()
    {
        var result = await AddAsync(new string('a', Job.TitleMaxLength + 1));

        Assert.Equal([JobProblem.TitleTooLong], result.Problems);
        Assert.Null(result.Job);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ATitleOf200CharactersIsAdded()
    {
        var title = new string('a', Job.TitleMaxLength);

        var result = await AddAsync(title);

        Assert.Empty(result.Problems);
        Assert.Equal(title, Assert.Single(await jobs.ListAsync(houseId)).Title);
    }

    [Fact]
    public async Task TheLengthIsCountedAfterTrimming()
    {
        var title = new string('a', Job.TitleMaxLength);

        var result = await AddAsync($"  {title}  ");

        Assert.Empty(result.Problems);
        Assert.Equal(title, Assert.Single(await jobs.ListAsync(houseId)).Title);
    }

    [Fact]
    public async Task ADescriptionIsStoredWithTheJob()
    {
        await AddAsync("Fix the leaking tap", "Washer is worn. Check the stopcock too.");

        Assert.Equal("Washer is worn. Check the stopcock too.", Assert.Single(await jobs.ListAsync(houseId)).Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n \n ")]
    public async Task AMissingOrBlankDescriptionMeansNoDescription(string? description)
    {
        var result = await AddAsync("Fix the leaking tap", description);

        Assert.Empty(result.Problems);
        Assert.Null(Assert.Single(await jobs.ListAsync(houseId)).Description);
    }

    [Theory]
    [InlineData("  Line one\r\nLine two  ", "Line one\nLine two")]
    [InlineData("One\rTwo", "One\nTwo")]
    [InlineData("One\r\n\r\nTwo\rThree\nFour", "One\n\nTwo\nThree\nFour")]
    public async Task TheDescriptionIsTrimmedAndItsLineBreaksBecomeNewLines(string typed, string stored)
    {
        await AddAsync("Fix the leaking tap", typed);

        Assert.Equal(stored, Assert.Single(await jobs.ListAsync(houseId)).Description);
    }

    [Fact]
    public async Task ADescriptionOf2000CharactersIsAddedWhole()
    {
        var description = new string('d', Job.DescriptionMaxLength);

        var result = await AddAsync("Fix the leaking tap", $"  {description}  ");

        Assert.Empty(result.Problems);
        Assert.Equal(description, Assert.Single(await jobs.ListAsync(houseId)).Description);
    }

    [Fact]
    public async Task ADescriptionOf2001CharactersIsRefusedAndNothingIsStored()
    {
        var result = await AddAsync("Mend the fence", new string('d', Job.DescriptionMaxLength + 1));

        Assert.Equal([JobProblem.DescriptionTooLong], result.Problems);
        Assert.Null(result.Job);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task ALineBreakFromABrowserCountsAsOneCharacter()
    {
        var description = new string('a', 1998) + "\r\n" + "b";

        var result = await AddAsync("Fix the leaking tap", description);

        Assert.Empty(result.Problems);
        Assert.Equal(Job.DescriptionMaxLength, Assert.Single(await jobs.ListAsync(houseId)).Description?.Length);
    }

    [Fact]
    public async Task AnEmptyTitleAndATooLongDescriptionAreBothReported()
    {
        var result = await AddAsync("", new string('d', Job.DescriptionMaxLength + 1));

        Assert.Equal([JobProblem.TitleEmpty, JobProblem.DescriptionTooLong], result.Problems);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    private Task<AddJobResult> AddAsync(string? title, string? description = null) =>
        new AddJob(jobs, areas, new FixedClock(Now)).AddAsync(houseId, title, description);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
