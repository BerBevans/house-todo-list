using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class AddAreaTests
{
    private readonly FakeAreaRepository areas = new();
    private readonly HouseId houseId = HouseId.New();

    [Fact]
    public async Task ANameMakesAnAreaOfTheHouse()
    {
        var result = await AddAsync("Bathroom 2");

        var added = Assert.Single(areas.Added);
        Assert.Null(result.Problem);
        Assert.Equal(added, result.Area);
        Assert.Equal(("Bathroom 2", houseId), (added.Name, added.HouseId));
        Assert.NotEqual(default, added.Id);
        Assert.Equal([added], await areas.ListAsync(houseId));
    }

    [Fact]
    public async Task TheAreaNameIsTrimmed()
    {
        var result = await AddAsync("  Garden  ");

        Assert.Equal("Garden", result.Area?.Name);
        Assert.Equal("Garden", Assert.Single(areas.Added).Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnEmptyAreaNameIsRefusedAndTheRepositoryIsNotAsked(string? name)
    {
        var result = await AddAsync(name);

        Assert.Equal(AreaProblem.NameEmpty, result.Problem);
        Assert.Null(result.Area);
        Assert.Empty(areas.Added);
    }

    [Fact]
    public async Task AnAreaNameOf101CharactersIsRefusedAndTheRepositoryIsNotAsked()
    {
        var result = await AddAsync(new string('a', 101));

        Assert.Equal(AreaProblem.NameTooLong, result.Problem);
        Assert.Null(result.Area);
        Assert.Empty(areas.Added);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task AnAreaNameOf100CharactersIsAddedCountedAfterTrimming(string padding)
    {
        var name = new string('a', 100);

        var result = await AddAsync($"{padding}{name}{padding}");

        Assert.Null(result.Problem);
        Assert.Equal(name, result.Area?.Name);
    }

    [Fact]
    public async Task ANameTheHouseAlreadyHasIsRefused()
    {
        areas.TakenNames.Add("Garden");

        var result = await AddAsync(" Garden ");

        Assert.Equal(AreaProblem.NameTaken, result.Problem);
        Assert.Null(result.Area);
    }

    [Fact]
    public async Task WholeHouseIsRefusedAsAnAreaNameAndTheRepositoryIsNotAsked()
    {
        var result = await AddAsync("Whole house");

        Assert.Equal(AreaProblem.NameKeptForNoArea, result.Problem);
        Assert.Null(result.Area);
        Assert.Empty(areas.Added);
    }

    [Theory]
    [InlineData("whole house")]
    [InlineData("WHOLE HOUSE")]
    [InlineData("wHoLe HoUsE")]
    [InlineData("  Whole house  ")]
    public async Task WholeHouseIsRefusedWhateverItsCaseAndSurroundingSpaces(string name)
    {
        var result = await AddAsync(name);

        Assert.Equal(AreaProblem.NameKeptForNoArea, result.Problem);
        Assert.Null(result.Area);
        Assert.Empty(areas.Added);
    }

    [Theory]
    [InlineData("Whole house extension")]
    [InlineData("The whole house")]
    [InlineData("Whole  house")]
    public async Task ANameThatOnlyContainsTheWordsWholeHouseIsAdded(string name)
    {
        var result = await AddAsync(name);

        Assert.Null(result.Problem);
        Assert.Equal(name, result.Area?.Name);
    }

    [Fact]
    public void TheLongestAreaNameIs100Characters()
    {
        Assert.Equal(100, Area.NameMaxLength);
    }

    private Task<AddAreaResult> AddAsync(string? name) => new AddArea(areas).AddAsync(houseId, name);
}
