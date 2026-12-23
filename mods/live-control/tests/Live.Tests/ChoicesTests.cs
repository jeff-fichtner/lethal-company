using Live.Tools.Thinking;

namespace Live.Tests;

public class ChoicesTests
{
    [Fact]
    public void NextFind_TakesTheMostValueForEachExtraMetre()
    {
        Find[] finds = [new(60, 50, 60), new(30, 5, 12)];
        Assert.Equal(1, Choices.NextFind(finds, outNow: 10, metresLeft: 500, freeSlots: 4));
    }

    [Fact]
    public void NextFind_OnTheWayOutCostsOnlyThePickUp()
    {
        Find[] finds = [new(20, 40, 60), new(25, 10, 130)];
        Assert.Equal(0, Choices.NextFind(finds, outNow: 100, metresLeft: 500, freeSlots: 4));
    }

    [Fact]
    public void NextFind_LeavesWhatThereIsNoTimeFor()
    {
        Find[] finds = [new(100, 80, 80)];
        Assert.Equal(-1, Choices.NextFind(finds, outNow: 10, metresLeft: 150, freeSlots: 4));
    }

    [Fact]
    public void NextFind_WithFullHands_IsNothing()
    {
        Find[] finds = [new(100, 5, 5)];
        Assert.Equal(-1, Choices.NextFind(finds, outNow: 10, metresLeft: 500, freeSlots: 0));
    }

    [Fact]
    public void NextFind_KeepsTwoHandedItemsForTheLastSlot()
    {
        Find[] finds = [new(50, 10, 10, twoHanded: true), new(30, 10, 10)];
        Assert.Equal(1, Choices.NextFind(finds, outNow: 10, metresLeft: 500, freeSlots: 4));
        Assert.Equal(0, Choices.NextFind(finds, outNow: 10, metresLeft: 500, freeSlots: 1));
    }

    [Theory]
    [InlineData(new[] { 40, 60, 30, 75 }, 130, 130)]
    [InlineData(new[] { 40, 60, 30, 75 }, 131, 135)]
    [InlineData(new[] { 10, 10 }, 130, 20)]
    [InlineData(new[] { 200 }, 130, 200)]
    [InlineData(new[] { 33, 33, 33, 33, 33 }, 130, 132)]
    public void ToSell_ReachesTheAmountWithTheLeastToSpare(int[] values, int wanted, int sold)
    {
        var chosen = Choices.ToSell(values, wanted);
        Assert.Equal(sold, chosen.Sum(i => values[i]));
        Assert.Equal(chosen.Count, chosen.Distinct().Count());
    }
}
