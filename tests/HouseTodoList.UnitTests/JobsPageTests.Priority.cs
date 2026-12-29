using System.Net;
using System.Text.RegularExpressions;
using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed partial class JobsPageTests
{
    private const string PriorityMessage = "<p id=\"Priority-error\" class=\"error\" role=\"alert\">Choose High, Medium or Low.</p>";

    [Fact]
    public async Task TheAddFormHasAPriorityDropdownBetweenTheDescriptionAndTheButtonWithMediumSelected()
    {
        var page = await Load();

        var field = PriorityField(page);
        var options = Regex.Matches(page, "<option value=\"([^\"]*)\"[^>]*>([^<]*)</option>");
        Assert.Contains("name=\"Priority\"", field, StringComparison.Ordinal);
        Assert.Matches("""(?s)</textarea>\s*<label for="Priority">Priority</label>\s*<select[^>]*>.*?</select>\s*<button type="submit">Add job</button>""", page);
        Assert.Equal(["High=High", "Medium=Medium", "Low=Low"], options.Select(option => $"{option.Groups[1].Value}={option.Groups[2].Value}"));
        Assert.Equal("Medium", SelectedPriority(page));
        Assert.DoesNotContain("aria-describedby", field, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"Priority-error\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachAddedJobShowsTheChosenPriority()
    {
        using var high = await SubmitWithPriority("High", "Fix gutter");
        using var low = await SubmitWithPriority("Low", "Paint shed");
        using var medium = await SubmitWithPriority("Medium", "Buy bath");
        var page = await Load();

        Assert.All([high, low, medium], response => Assert.Equal("/", response.Headers.Location?.OriginalString));
        Assert.All([high, low, medium], response => Assert.Equal(HttpStatusCode.Found, response.StatusCode));
        Assert.Contains("High priority", Row(page, "open-jobs", "Fix gutter"), StringComparison.Ordinal);
        Assert.Contains("Low priority", Row(page, "open-jobs", "Paint shed"), StringComparison.Ordinal);
        Assert.Contains("Medium priority", Row(page, "open-jobs", "Buy bath"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDropdownIsBackOnMediumAfterAnAdd()
    {
        using var response = await SubmitWithPriority("High", "Fix gutter");

        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("Medium", SelectedPriority(page));
    }

    [Fact]
    public async Task AFormPostedWithNoPriorityAddsAMediumJob()
    {
        using var response = await Submit("Fix gutter");

        var page = await Load();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Contains("Medium priority", Row(page, "open-jobs", "Fix gutter"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Urgent")]
    [InlineData("1")]
    [InlineData("high")]
    [InlineData("HIGH")]
    [InlineData("Medium ")]
    public async Task APriorityThatIsNotExactlyHighMediumOrLowAddsNothing(string posted)
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Old job", AccessApp.Now));

        using var response = await SubmitWithPriority(posted, "Fix gutter");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Old job", Assert.Single(await jobs.ListAsync(houseId)).Title);
        Assert.DoesNotContain(">Fix gutter</div>", await Load(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusedPriorityIsExplainedAndTheTitleAndDescriptionAreKept()
    {
        using var response = await SubmitWithPriority("Urgent", "Fix gutter", "Back wall");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains(PriorityMessage, page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Priority-error\"", PriorityField(page), StringComparison.Ordinal);
        Assert.Equal("Medium", SelectedPriority(page));
        Assert.Contains("value=\"Fix gutter\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains(">Back wall</textarea>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", TitleField(page), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", DescriptionField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusedTitleKeepsTheChosenPriority()
    {
        using var response = await SubmitWithPriority("High", "");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Equal("High", SelectedPriority(page));
        Assert.DoesNotContain("id=\"Priority-error\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-describedby", PriorityField(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TitleDescriptionAndPriorityProblemsAreAllReportedAndNothingIsAdded()
    {
        using var response = await SubmitWithPriority("Urgent", "", new string('d', Job.DescriptionMaxLength + 1));
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains("Enter a title.", page, StringComparison.Ordinal);
        Assert.Contains("The description must be 2,000 characters or fewer.", page, StringComparison.Ordinal);
        Assert.Contains(PriorityMessage, page, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Title-error\"", TitleField(page), StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Description-error\"", DescriptionField(page), StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"Priority-error\"", PriorityField(page), StringComparison.Ordinal);
        Assert.Empty(await jobs.ListAsync(houseId));
    }

    [Fact]
    public async Task AHighJobAddedThroughThePageStaysHighWhenEditedMarkedDoneAndBroughtBack()
    {
        using var added = await SubmitWithPriority("High", "Fix gutter");
        var gutter = Assert.Single(await jobs.ListAsync(houseId));

        using var saved = await app.SubmitFormAsync($"/jobs/{gutter.Id.Value}/edit", [new("Title", "Mend gutter"), new("Description", "At the back")]);
        var edited = await Load();
        using var marked = await app.PressAsync("Mark done Mend gutter");
        var done = await Load();
        using var undone = await app.PressAsync("Undo Mend gutter");
        var reopened = await Load();

        Assert.Contains("High priority", Row(edited, "open-jobs", "Mend gutter"), StringComparison.Ordinal);
        Assert.Contains("High priority", Row(done, "done-jobs", "Mend gutter"), StringComparison.Ordinal);
        Assert.Contains("High priority", Row(reopened, "open-jobs", "Mend gutter"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDropdownIsStyledLikeTheTextFields()
    {
        var page = await Load();

        Assert.Contains("form select, form label, form input, form textarea, form button { display: block; box-sizing: border-box; font-size: 1rem; }", page, StringComparison.Ordinal);
        Assert.Contains("form select, form input, form textarea { width: 100%; min-height: 44px; padding: 0.5rem; }", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePriorityLineOfOpenAndDoneJobsIsSmallerAndMuted()
    {
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Fix gutter", AccessApp.Now));
        await jobs.AddAsync(new Job(JobId.New(), houseId, "Buy bath", AccessApp.Now, Done: true));

        var page = await Load();

        Assert.Equal(".job-priority { font-size: 0.875rem; color: #595959; }", Assert.Single(Regex.Matches(page, @"\.job-priority\b[^{}]*\{[^}]*\}")).Value);
        Assert.Contains("<div class=\"job-priority\">Medium priority</div>", Row(page, "open-jobs", "Fix gutter"), StringComparison.Ordinal);
        Assert.Contains("<div class=\"job-priority\">Medium priority</div>", Row(page, "done-jobs", "Buy bath"), StringComparison.Ordinal);
    }

    private static string PriorityField(string page) => Field(page, "<select[^>]*\\bid=\"Priority\"[^>]*>");

    private static string SelectedPriority(string page) =>
        Assert.Single(Regex.Matches(page, "<option value=\"([^\"]*)\" selected=\"selected\">")).Groups[1].Value;

    private Task<HttpResponseMessage> SubmitWithPriority(string priority, string title, string description = "") =>
        app.SubmitFormAsync("/", [new("Title", title), new("Description", description), new("Priority", priority)]);
}
