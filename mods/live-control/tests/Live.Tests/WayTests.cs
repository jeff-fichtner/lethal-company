using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

public class WayTests
{
    private static readonly Vector3[] TenMetresEast = [new(0, 0, 0), new(10, 0, 0)];

    [Fact]
    public void Length_AddsEveryStretch()
    {
        Assert.Equal(14, Way.Length([new(0, 0, 0), new(10, 0, 0), new(10, 0, 4)]), 3);
    }

    [Fact]
    public void Exposure_CountsTheMetresInsideTheCircle()
    {
        Danger[] dangers = [new("mine", new(5, 0, 0), 2)];
        Assert.Equal(4, Way.Exposure(TenMetresEast, dangers), 3);
    }

    [Fact]
    public void Exposure_IsTimesTheWeight()
    {
        Danger[] dangers = [new("mine", new(5, 0, 0), 2, 10)];
        Assert.Equal(40, Way.Exposure(TenMetresEast, dangers), 3);
    }

    [Theory]
    [InlineData(5, 0, 3)]
    [InlineData(-4, 0, 0)]
    [InlineData(5, 8, 0)]
    public void Exposure_IsNothingForADangerBesideBehindOrOnAnotherStorey(float x, float y, float z)
    {
        Danger[] dangers = [new("mine", new(x, y, z), 2)];
        Assert.Equal(0, Way.Exposure(TenMetresEast, dangers));
    }

    [Fact]
    public void Exposure_CountsOnlyThePartOfTheWayThatIsWalked()
    {
        Danger[] dangers = [new("turret", new(0, 0, 0), 3)];
        Assert.Equal(3, Way.Exposure(TenMetresEast, dangers), 3);
    }

    [Fact]
    public void FirstMet_NamesTheDangerReachedFirst()
    {
        Vector3[] way = [new(0, 0, 0), new(10, 0, 0), new(20, 0, 0)];
        Danger[] dangers = [new("far", new(18, 0, 0), 1), new("near", new(5, 0, 0), 1)];
        Assert.Equal("near", Way.FirstMet(way, dangers)?.Name);
        Assert.Null(Way.FirstMet(way, []));
    }
}
