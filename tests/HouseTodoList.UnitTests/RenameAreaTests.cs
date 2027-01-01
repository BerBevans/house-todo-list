using HouseTodoList.Core;

namespace HouseTodoList.UnitTests;

public sealed class RenameAreaTests
{
    private readonly FakeAreaRepository areas = new();
    private readonly HouseId houseId = HouseId.New();

    public static TheoryData<string> GoodAndBadNames => ["Pantry", "", new string('a', 101), "Whole house", "Garden"];

    [Fact]
    public async Task ARenamedAreaKeepsItsIdAndTakesTheTrimmedName()
    {
        var kitchen = await HaveAsync(houseId, "Kitchen");
        var garden = await HaveAsync(houseId, "Garden");

        var result = await RenameAsync(kitchen.Id, "  Pantry  ");

        var renamed = kitchen with { Name = "Pantry" };
        Assert.Equal(new RenameAreaResult(true, Area: renamed), result);
        Assert.Equal([garden, renamed], await areas.ListAsync(houseId));
    }

    [Theory]
    [InlineData("", AreaProblem.NameEmpty)]
    [InlineData("   ", AreaProblem.NameEmpty)]
    [InlineData("whole HOUSE", AreaProblem.NameKeptForNoArea)]
    public async Task ARenameToANameThatBreaksTheRulesIsRefused(string name, AreaProblem problem)
    {
        var kitchen = await HaveAsync(houseId, "Kitchen");

        var result = await RenameAsync(kitchen.Id, name);

        Assert.Equal(new RenameAreaResult(true, problem), result);
        Assert.Equal([kitchen], areas.Added);
    }

    [Fact]
    public async Task ARenameToANameOf101CharactersIsRefused()
    {
        var kitchen = await HaveAsync(houseId, "Kitchen");

        var result = await RenameAsync(kitchen.Id, new string('a', 101));

        Assert.Equal(new RenameAreaResult(true, AreaProblem.NameTooLong), result);
        Assert.Equal([kitchen], areas.Added);
    }

    [Fact]
    public async Task ARenameToANameOf100CharactersAfterTrimmingIsAccepted()
    {
        var kitchen = await HaveAsync(houseId, "Kitchen");
        var name = new string('a', 100);

        var result = await RenameAsync(kitchen.Id, $"  {name}  ");

        Assert.Equal(new RenameAreaResult(true, Area: kitchen with { Name = name }), result);
    }

    [Theory]
    [InlineData("Garden")]
    [InlineData("GARDEN")]
    public async Task ARenameToAnotherAreasNameIsRefused(string name)
    {
        var kitchen = await HaveAsync(houseId, "Kitchen");
        var garden = await HaveAsync(houseId, "Garden");

        var result = await RenameAsync(kitchen.Id, name);

        Assert.Equal(new RenameAreaResult(true, AreaProblem.NameTaken), result);
        Assert.Equal([kitchen, garden], areas.Added);
    }

    [Theory]
    [InlineData("Garden", "Garden")]
    [InlineData("garden", "garden")]
    [InlineData(" Garden ", "Garden")]
    public async Task AnAreaMayKeepItsOwnNameOrChangeItsCase(string name, string stored)
    {
        var garden = await HaveAsync(houseId, "Garden");

        var result = await RenameAsync(garden.Id, name);

        Assert.Equal(new RenameAreaResult(true, Area: garden with { Name = stored }), result);
        Assert.Equal(stored, Assert.Single(areas.Added).Name);
    }

    [Theory]
    [MemberData(nameof(GoodAndBadNames))]
    public async Task RenamingAnAreaTheHouseDoesNotHaveIsNotFoundWhateverTheName(string name)
    {
        var garden = await HaveAsync(houseId, "Garden");

        var result = await RenameAsync(AreaId.New(), name);

        Assert.Equal(new RenameAreaResult(false), result);
        Assert.Equal([garden], areas.Added);
    }

    [Fact]
    public async Task AnAreaThatGoesBeforeTheSaveIsNotFound()
    {
        var garden = await HaveAsync(houseId, "Garden");
        areas.RemoveWhenListed = garden.Id;

        var result = await RenameAsync(garden.Id, "Pantry");

        Assert.Equal(new RenameAreaResult(false), result);
        Assert.Empty(areas.Added);
    }

    [Theory]
    [InlineData("Workshop")]
    [InlineData("")]
    public async Task AnotherHousesAreaIsNotFoundAndNotChanged(string name)
    {
        var shed = await HaveAsync(HouseId.New(), "Shed");

        var result = await RenameAsync(shed.Id, name);

        Assert.Equal(new RenameAreaResult(false), result);
        Assert.Equal([shed], areas.Added);
    }

    [Fact]
    public async Task AnotherHousesNamesAreNotTaken()
    {
        var garden = await HaveAsync(HouseId.New(), "Garden");
        var kitchen = await HaveAsync(houseId, "Kitchen");

        var result = await RenameAsync(kitchen.Id, "Garden");

        var renamed = kitchen with { Name = "Garden" };
        Assert.Equal(new RenameAreaResult(true, Area: renamed), result);
        Assert.Equal([garden, renamed], areas.Added);
    }

    private async Task<Area> HaveAsync(HouseId house, string name)
    {
        var area = new Area(AreaId.New(), house, name);
        var added = await areas.AddAsync(area).ConfigureAwait(true);
        Assert.True(added);
        return area;
    }

    private Task<RenameAreaResult> RenameAsync(AreaId areaId, string name) => new RenameArea(areas).RenameAsync(houseId, areaId, name);
}
