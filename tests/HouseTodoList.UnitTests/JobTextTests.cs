using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class JobTextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t\r\n ")]
    public void AMissingOrBlankTitleIsReportedAsEmptyOnly(string? title)
    {
        var check = JobText.Check(title, null);

        Assert.Equal([JobProblem.TitleEmpty], check.Problems);
    }

    [Fact]
    public void ATitleOf201CharactersOnceTrimmedIsReportedAsTooLongOnly()
    {
        var check = JobText.Check($"  {new string('a', Job.TitleMaxLength + 1)}  ", null);

        Assert.Equal([JobProblem.TitleTooLong], check.Problems);
    }

    [Fact]
    public void ATitleOf200CharactersOnceTrimmedHasNoProblemAndComesBackTrimmed()
    {
        var title = new string('a', Job.TitleMaxLength);

        var check = JobText.Check($"  {title}  ", null);

        Assert.Empty(check.Problems);
        Assert.Equal(title, check.Title);
    }

    [Fact]
    public void ADescriptionOf2001CharactersOnceTidiedIsReportedAsTooLong()
    {
        var description = new string('d', Job.DescriptionMaxLength - 1) + "\r\nd";

        var check = JobText.Check("Mend the fence", $"  {description}  ");

        Assert.Equal([JobProblem.DescriptionTooLong], check.Problems);
    }

    [Fact]
    public void ADescriptionOf2000CharactersOnceTidiedHasNoProblem()
    {
        var description = new string('d', Job.DescriptionMaxLength - 2) + "\r\nd";

        var check = JobText.Check("Mend the fence", $"  {description}  ");

        Assert.Empty(check.Problems);
        Assert.Equal(Job.DescriptionMaxLength, check.Description?.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n \r ")]
    public void AMissingOrBlankDescriptionIsNoProblemAndComesBackAsNull(string? description)
    {
        var check = JobText.Check("Mend the fence", description);

        Assert.Empty(check.Problems);
        Assert.Null(check.Description);
    }

    [Fact]
    public void TheDescriptionComesBackTrimmedWithNewLineBreaks()
    {
        var check = JobText.Check("Mend the fence", "  One\r\nTwo\rThree  ");

        Assert.Equal("One\nTwo\nThree", check.Description);
    }

    [Fact]
    public void AnEmptyTitleAndATooLongDescriptionAreBothReportedTitleFirst()
    {
        var check = JobText.Check("", new string('d', Job.DescriptionMaxLength + 1));

        Assert.Equal([JobProblem.TitleEmpty, JobProblem.DescriptionTooLong], check.Problems);
    }
}
