using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed partial class AddJobTests
{
    [Theory]
    [InlineData(null, JobPriority.Medium)]
    [InlineData("High", JobPriority.High)]
    [InlineData("Medium", JobPriority.Medium)]
    [InlineData("Low", JobPriority.Low)]
    public async Task AJobTakesThePostedPriorityAndIsMediumWhenNoneIsPosted(string? posted, JobPriority stored)
    {
        await new AddJob(jobs, areas, new FixedClock(Now)).AddAsync(houseId, "Fix gutter", null, posted);

        Assert.Equal(stored, Assert.Single(await jobs.ListAsync(houseId)).Priority);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Urgent")]
    [InlineData("1")]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("high")]
    [InlineData("HIGH")]
    [InlineData("Medium ")]
    public async Task APriorityThatIsNotExactlyAPriorityNameIsRefusedAfterTheTextProblems(string posted)
    {
        var result = await new AddJob(jobs, areas, new FixedClock(Now))
            .AddAsync(houseId, "", new string('d', Job.DescriptionMaxLength + 1), posted);

        Assert.Equal([JobProblem.TitleEmpty, JobProblem.DescriptionTooLong, JobProblem.PriorityInvalid], result.Problems);
        Assert.Null(result.Job);
        Assert.Empty(await jobs.ListAsync(houseId));
    }
}
