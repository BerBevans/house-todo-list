using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class IdTests
{
    [Fact]
    public void TwoNewHouseIdsAreNeverEqual()
    {
        Assert.NotEqual(HouseId.New(), HouseId.New());
    }

    [Fact]
    public void TwoNewMemberIdsAreNeverEqual()
    {
        Assert.NotEqual(MemberId.New(), MemberId.New());
    }

    [Fact]
    public void TwoNewJobIdsAreNeverEqual()
    {
        Assert.NotEqual(JobId.New(), JobId.New());
    }

    [Fact]
    public void TwoNewAreaIdsAreNeverEqual()
    {
        Assert.NotEqual(AreaId.New(), AreaId.New());
    }

    [Fact]
    public void TheTextOfAGuidParsesToThatJobId()
    {
        var expected = JobId.New();

        var parsed = JobId.TryParse(expected.Value.ToString(), out var id);

        Assert.True(parsed);
        Assert.Equal(expected, id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public void TextThatIsNotAGuidDoesNotParseToAJobId(string? text)
    {
        var parsed = JobId.TryParse(text, out var id);

        Assert.False(parsed);
        Assert.Equal(default, id);
    }

    [Fact]
    public void AJobHoldsWhatItWasCreatedWith()
    {
        var id = JobId.New();
        var houseId = HouseId.New();
        var created = new DateTimeOffset(2026, 12, 6, 15, 49, 9, TimeSpan.Zero);

        var job = new Job(id, houseId, "Fix the gutter", created);

        Assert.Equal(id, job.Id);
        Assert.Equal(houseId, job.HouseId);
        Assert.Equal("Fix the gutter", job.Title);
        Assert.Equal(created, job.Created);
        Assert.Equal(200, Job.TitleMaxLength);
    }
}
