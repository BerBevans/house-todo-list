using HouseTodoList.Core;

namespace HouseTodoList.IntegrationTests;

public sealed partial class JobStorageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task JobsOfOnePriorityAreListedOldestFirstThenById(bool storedInReverse)
    {
        var created = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        Job[] toAdd =
        [
            new(new JobId(Guid.Parse("11111111-1111-1111-1111-111111111111")), houseId, "later", created.AddHours(1)),
            new(new JobId(Guid.Parse("77777777-7777-7777-7777-777777777777")), houseId, "larger ID", created),
            new(new JobId(Guid.Parse("44444444-4444-4444-4444-444444444444")), houseId, "smaller ID", created),
        ];

        var listed = await AddAndListAsync(storedInReverse ? [.. toAdd.Reverse()] : toAdd).ConfigureAwait(true);

        Assert.Equal(["smaller ID", "larger ID", "later"], listed.Select(j => j.Title));
    }

    [Fact]
    public async Task ANewerHighJobIsListedBeforeAnOlderLowJob()
    {
        var low = new Job(JobId.New(), houseId, "low", DateTimeOffset.UnixEpoch, Priority: JobPriority.Low);
        var high = new Job(JobId.New(), houseId, "high", DateTimeOffset.UnixEpoch.AddHours(1), Priority: JobPriority.High);

        var listed = await AddAndListAsync(low, high).ConfigureAwait(true);

        Assert.Equal([high, low], listed);
    }

    [Fact]
    public async Task AnotherHousesJobsAreNeitherListedNorChangeTheOrder()
    {
        var otherHouse = HouseId.New();
        static Job Of(HouseId house, string title, int hour, JobPriority priority) =>
            new(JobId.New(), house, title, DateTimeOffset.UnixEpoch.AddHours(hour), Priority: priority);
        Job[] toAdd =
        [
            Of(otherHouse, "their low", 0, JobPriority.Low),
            Of(otherHouse, "their medium", 1, JobPriority.Medium),
            Of(houseId, "low", 2, JobPriority.Low),
            Of(houseId, "newer medium", 4, JobPriority.Medium),
            Of(houseId, "older medium", 3, JobPriority.Medium),
            Of(houseId, "high", 5, JobPriority.High),
            Of(otherHouse, "their high", 6, JobPriority.High),
        ];

        var listed = await RunAsync(async (db, jobs) =>
        {
            db.Houses.Add(new House(otherHouse, "Next door"));
            await db.SaveChangesAsync().ConfigureAwait(false);
            foreach (var job in toAdd)
            {
                await jobs.AddAsync(job).ConfigureAwait(false);
            }

            return await jobs.ListAsync(houseId).ConfigureAwait(false);
        }).ConfigureAwait(true);

        Assert.Equal(["high", "older medium", "newer medium", "low"], listed.Select(j => j.Title));
    }
}
