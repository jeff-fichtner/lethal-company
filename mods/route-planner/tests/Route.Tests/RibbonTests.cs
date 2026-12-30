using System.Numerics;
using Route.Guide.Thinking;

namespace Route.Tests;

public class RibbonTests
{
    private static readonly Vector3[] NorthThenEast = [new(0, 0, 0), new(0, 0, 10), new(10, 0, 10)];

    [Fact]
    public void Ahead_LeavesOutTheFirstMetresAcrossCorners()
    {
        Assert.Equal([new(2, 0, 10), new(10, 0, 10)], Ribbon.Ahead(NorthThenEast, 12));
    }

    [Fact]
    public void Ahead_OfAWayShorterThanThat_IsNothing()
    {
        Assert.Empty(Ribbon.Ahead(NorthThenEast, 20));
    }

    [Fact]
    public void ToTheRight_KeepsTheSameDistanceRoundACorner()
    {
        var moved = Ribbon.ToTheRight(NorthThenEast, 1);

        Near(new(1, 0, 0), moved[0]);
        Near(new(1, 0, 9), moved[1]);
        Near(new(10, 0, 9), moved[2]);
    }

    [Fact]
    public void ToTheRight_ThereAndBack_LieOnBothSidesOfTheWay()
    {
        var there = Ribbon.ToTheRight([new(0, 0, 0), new(0, 0, 10)], 0.2f);
        var back = Ribbon.ToTheRight([new(0, 0, 10), new(0, 0, 0)], 0.2f);

        Near(new(0.2f, 0, 0), there[0]);
        Near(new(-0.2f, 0, 0), back[1]);
    }

    [Fact]
    public void ToTheRight_WhereTheWayDoublesBack_StaysClose()
    {
        var moved = Ribbon.ToTheRight([new(0, 0, 0), new(0, 0, 10), new(0.1f, 0, 0)], 0.2f);

        Assert.True(Vector3.Distance(moved[1], new(0, 0, 10)) <= 0.41f);
    }

    [Fact]
    public void ToTheRight_UpALadder_KeepsTheSideOfTheStretchBefore()
    {
        var moved = Ribbon.ToTheRight([new(0, 0, 0), new(0, 0, 5), new(0, 8, 5)], 1);

        Near(new(1, 0, 5), moved[1]);
        Near(new(1, 8, 5), moved[2]);
    }

    [Fact]
    public void ToTheRight_OfAWayStraightUp_IsTheWay()
    {
        Assert.Equal([new(0, 0, 0), new(0, 8, 0)], Ribbon.ToTheRight([new(0, 0, 0), new(0, 8, 0)], 1));
    }

    [Fact]
    public void InSteps_KeepsEveryCornerAndNoGapLongerThanAStep()
    {
        var points = Ribbon.InSteps(NorthThenEast, 3);

        Assert.All(NorthThenEast, c => Assert.Contains(c, points));
        Assert.All(points.Zip(points.Skip(1)), p => Assert.InRange(Vector3.Distance(p.First, p.Second), 0.1f, 3.001f));
    }

    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"{actual} is not at {expected}");
    }
}
