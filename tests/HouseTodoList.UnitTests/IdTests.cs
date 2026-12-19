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
}
