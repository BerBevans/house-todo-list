using HouseTodoList.Core;
using static HouseTodoList.UnitTests.JobLists;

namespace HouseTodoList.UnitTests;

public sealed partial class JobsPageTests
{
    [Fact]
    public async Task OpenJobsAreListedHighThenMediumThenLow()
    {
        await AddInTurn(("Paint shed", JobPriority.Low), ("Fix gutter", JobPriority.High), ("Buy bath", JobPriority.Medium));

        var page = await Load();

        Assert.Equal(["Fix gutter", "Buy bath", "Paint shed"], TitlesIn(page, "open-jobs"));
    }

    [Fact]
    public async Task DoneJobsAreListedInPriorityOrderApartFromTheOpenJobs()
    {
        await AddInTurn(("Old shed", JobPriority.Low), ("Old gutter", JobPriority.High), ("Old bath", JobPriority.Medium));
        foreach (var job in await jobs.ListAsync(houseId))
        {
            await jobs.MarkDoneAsync(houseId, job.Id);
        }

        await jobs.AddAsync(new Job(JobId.New(), houseId, "Open job", AccessApp.Now, Priority: JobPriority.Low));

        var page = await Load();

        Assert.Equal(["Old gutter", "Old bath", "Old shed"], TitlesIn(page, "done-jobs"));
        Assert.Equal(["Open job"], TitlesIn(page, "open-jobs"));
    }

    /// <summary>Stores open jobs of the member's house, each created a minute after the one before.</summary>
    private async Task AddInTurn(params (string Title, JobPriority Priority)[] toAdd)
    {
        foreach (var (index, (title, priority)) in toAdd.Index())
        {
            await jobs.AddAsync(new Job(JobId.New(), houseId, title, AccessApp.Now.AddMinutes(index - toAdd.Length), Priority: priority)).ConfigureAwait(false);
        }
    }
}
