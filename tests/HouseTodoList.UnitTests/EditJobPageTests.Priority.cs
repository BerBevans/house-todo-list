using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;
using static HouseTodoList.UnitTests.JobLists;

namespace HouseTodoList.UnitTests;

public sealed partial class EditJobPageTests
{
    private const string PriorityMessage = "<p id=\"Priority-error\" class=\"error\" role=\"alert\">Choose High, Medium or Low.</p>";

    [Theory]
    [InlineData(JobPriority.High)]
    [InlineData(JobPriority.Medium)]
    [InlineData(JobPriority.Low)]
    public async Task TheEditFormHasAPriorityDropdownShowingTheJobsPriority(JobPriority priority)
    {
        var job = await AddWithPriority("Paint shed", priority);

        var page = await Load(PathOf(job.Id));

        Assert.Matches(
            "</textarea>\\s*<label for=\"Priority\">Priority</label>\\s*<select id=\"Priority\" name=\"Priority\">\\s*"
            + "<option value=\"High\"[^>]*>High</option>\\s*<option value=\"Medium\"[^>]*>Medium</option>\\s*<option value=\"Low\"[^>]*>Low</option>\\s*"
            + "</select>\\s*<label for=\"Area\">Area</label>\\s*<select id=\"Area\" name=\"Area\">\\s*<option value=\"\"[^>]*>Whole house</option>\\s*"
            + "</select>\\s*<button type=\"submit\">Save changes</button>",
            page);
        Assert.Equal([priority.ToString()], SelectedIn(page));
        Assert.DoesNotContain("Priority-error", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANewPriorityIsSavedWithTheTitleAndDescriptionAndShownInTheList()
    {
        foreach (var priority in new[] { "High", "Low" })
        {
            using var response = await SaveWithPriority(tap.Id, priority, "Mend the tap", "New washer");
            var page = await Load("/");

            Assert.Equal(HttpStatusCode.Found, response.StatusCode);
            Assert.Equal("/", response.Headers.Location?.OriginalString);
            Assert.Matches($">Mend the tap</div>\\s*<div class=\"job-priority\">{priority} priority</div>\\s*<div class=\"job-description\">New washer</div>", page);
        }
    }

    [Theory]
    [InlineData("C", "C", "High", "A,C,B")]
    [InlineData("B", "B again", "Medium", "A,B again,C")]
    public async Task AChangedPriorityMovesTheJobAndAnUnchangedOneDoesNot(string edited, string title, string priority, string order)
    {
        ArgumentNullException.ThrowIfNull(order);
        jobs.Remove(tap.Id);
        Job[] added = [await AddWithPriority("A", JobPriority.High, -3), await AddWithPriority("B", JobPriority.Medium, -2), await AddWithPriority("C", JobPriority.Medium)];

        using var response = await SaveWithPriority(added.Single(job => job.Title == edited).Id, priority, title, "");

        Assert.Equal(order.Split(','), TitlesIn(await Load("/"), "open-jobs"));
        Assert.Equal(added.Select(job => job.Created), (await jobs.ListAsync(houseId)).Select(job => job.Created).Order());
    }

    [Theory]
    [InlineData(JobPriority.High)]
    [InlineData(JobPriority.Low)]
    public async Task APostWithNoPriorityFieldSavesTheTextAndKeepsThePriority(JobPriority priority)
    {
        var job = await AddWithPriority("Paint shed", priority);

        using var response = await Save(job.Id, "Paint the shed", "Green");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(job with { Title = "Paint the shed", Description = "Green" }, await jobs.FindAsync(houseId, job.Id));
        Assert.Matches($">Paint the shed</div>\\s*<div class=\"job-priority\">{priority} priority</div>", await Load("/"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Urgent")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("-1")]
    [InlineData("high")]
    [InlineData("HIGH")]
    [InlineData("Medium ")]
    public async Task APriorityThatIsNotExactlyOneOfTheThreeIsRefusedAndNothingIsSaved(string posted)
    {
        var job = await AddWithPriority("Paint shed", JobPriority.High);

        using var response = await SaveWithPriority(job.Id, posted, "New title", "New note");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task ARefusedPriorityShowsItsMessageSelectsTheJobsOwnAndKeepsTheText()
    {
        var job = await AddWithPriority("Paint shed", JobPriority.High);

        using var response = await SaveWithPriority(job.Id, "Urgent", "Fix gutter", "Back wall");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(PriorityMessage, page, StringComparison.Ordinal);
        Assert.Contains("<select id=\"Priority\" name=\"Priority\" aria-describedby=\"Priority-error\">", page, StringComparison.Ordinal);
        Assert.Equal(["High"], SelectedIn(page));
        Assert.Matches("<input id=\"Title\"[^>]*value=\"Fix gutter\"", page);
        Assert.Matches("<textarea id=\"Description\"[^>]*>Back wall</textarea>", page);
        Assert.DoesNotContain("aria-describedby=\"Title-error\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby=\"Description-error\"", page, StringComparison.Ordinal);
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    [Theory]
    [InlineData("Low", "Low")]
    [InlineData(null, "High")]
    public async Task ARefusedTitleKeepsAValidPostedPriorityAndOtherwiseTheJobsOwn(string? posted, string selected)
    {
        var job = await AddWithPriority("Paint shed", JobPriority.High);

        using var response = posted is null ? await Save(job.Id, "", "") : await SaveWithPriority(job.Id, posted, "", "");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Equal([selected], SelectedIn(page));
        Assert.DoesNotContain("Priority-error", page, StringComparison.Ordinal);
        Assert.Equal(job, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task TitleDescriptionAndPriorityProblemsAreAllShownTogether()
    {
        using var response = await SaveWithPriority(tap.Id, "Urgent", "", new string('d', Job.DescriptionMaxLength + 1));
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Contains("The description must be 2,000 characters or fewer.", page, StringComparison.Ordinal);
        Assert.Contains(PriorityMessage, page, StringComparison.Ordinal);
        Assert.All(["Title", "Description", "Priority"], field => Assert.Contains($"aria-describedby=\"{field}-error\"", page, StringComparison.Ordinal));
        Assert.Equal(tap, await Stored());
    }

    [Theory]
    [InlineData("Mend the tap", "Low")]
    [InlineData("", "Urgent")]
    public async Task ADoneJobsPriorityCannotBeChanged(string title, string posted)
    {
        var job = await AddWithPriority("Paint shed", JobPriority.High);
        await jobs.MarkDoneAsync(houseId, job.Id);

        using var response = await app.PostWithTokenFromAsync("/", PathOf(job.Id), [.. Fields(title, ""), new("Priority", posted)]);

        await AssertRefusedSave(response);
        Assert.Equal(job with { Done = true }, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task AJobMarkedDoneBeforeTheUpdateKeepsItsPriority()
    {
        var job = await AddWithPriority("Paint shed", JobPriority.High);
        jobs.MarkDoneWhenFound = true;

        using var response = await app.PostWithTokenFromAsync("/", PathOf(job.Id), [.. Fields("Mend the tap", ""), new("Priority", "Low")]);

        await AssertRefusedSave(response);
        Assert.Equal(job with { Done = true }, await jobs.FindAsync(houseId, job.Id));
    }

    [Fact]
    public async Task MarkingDoneAndUndoingKeepThePriority()
    {
        await AddWithPriority("Paint shed", JobPriority.Low);

        using var marked = await app.PressAsync("Mark done Paint shed");
        var done = ListWithId(await Load("/"), "done-jobs");
        using var undone = await app.PressAsync("Undo Paint shed");
        var open = ListWithId(await Load("/"), "open-jobs");

        Assert.All([done, open], list => Assert.Matches(">Paint shed</div>\\s*<div class=\"job-priority\">Low priority</div>", list));
    }

    private static IEnumerable<string> SelectedIn(string page) =>
        Regex.Matches(JobsPageTests.Dropdown(page, "Priority"), "<option value=\"(\\w+)\" selected=\"selected\">").Select(option => option.Groups[1].Value);

    private async Task<Job> AddWithPriority(string title, JobPriority priority, int hours = -1)
    {
        var job = new Job(JobId.New(), houseId, title, AccessApp.Now.AddHours(hours), Priority: priority);
        await jobs.AddAsync(job).ConfigureAwait(false);
        return job;
    }

    private Task<HttpResponseMessage> SaveWithPriority(JobId jobId, string priority, string title, string description) =>
        app.SubmitFormAsync(PathOf(jobId), [.. Fields(title, description), new("Priority", priority)]);
}
