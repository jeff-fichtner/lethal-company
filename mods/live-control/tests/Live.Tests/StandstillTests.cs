using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

/// <summary>What gets a player off a place where nothing goes on.</summary>
public class StandstillTests
{
    private static readonly Vector3 Here = new(3, 0, 3);

    [Fact]
    public void WalksCalledOffEveryFewSeconds_CountAsOneTrouble()
    {
        var feet = new Footing();
        var now = 0f;
        for (var walk = 0; walk < 5; walk++)
        {
            feet.Begin(Here, now);
            for (var frames = 0; frames < 30; frames++)
            {
                now += 0.1f;
                feet.Fails(Here, now);
            }
        }
        Assert.True(feet.Stuck > 9, $"only {feet.Stuck}");
    }

    [Fact]
    public void WalkBegunElsewhere_BeginsWithoutTrouble()
    {
        var feet = new Footing();
        feet.Begin(Here, 0);
        Assert.True(feet.Fails(Here, 1.1f));
        feet.Begin(Here + (Vector3.UnitX * 2), 1.2f);
        Assert.Equal(0, feet.Stuck);
    }

    [Fact]
    public void GettingOn_IsNoTrouble()
    {
        var feet = new Footing();
        feet.Begin(Here, 0);
        for (var second = 1; second < 20; second++)
        {
            Assert.False(feet.Fails(Here + (Vector3.UnitX * second), second * 1.1f));
        }
        Assert.Equal(0, feet.Stuck);
    }

    [Fact]
    public void StandingStill_IsNoticedOnceEachTime_AndCountedByPlace()
    {
        var still = new Standstill(20);
        Assert.Equal([21, 43], Noticed(still, Here, 0, 60).Select(n => n.second));
        Assert.Equal([1], Noticed(still, Here + (Vector3.UnitX * 30), 100, 130).Select(n => n.times));
        Assert.Equal([3], Noticed(still, Here, 200, 230).Select(n => n.times));

        static List<(int second, int times)> Noticed(Standstill still, Vector3 place, int from, int to)
        {
            return Enumerable.Range(from, to - from)
                .Select(s => (second: s, times: still.Times(place, s)))
                .Where(n => n.times > 0)
                .ToList();
        }
    }

    [Fact]
    public void WaitWithAReason_IsNoStandstill()
    {
        var still = new Standstill(20);
        for (var second = 0; second < 100; second++)
        {
            Assert.Equal(0, still.Times(Here, second));
            if (second % 10 == 0)
            {
                still.Rest();
            }
        }
    }

    [Fact]
    public void StepThatSeemedShut_IsAWayAgain_OnceAllIsLookedAtAnew()
    {
        var ground = Corridor();
        ground.Shut(new Vector3(3, 0, 0), new Vector3(6, 0, 0));
        Assert.Null(ground.Way(Vector3.Zero, new Vector3(6, 0, 0), false, []));
        ground.LookAgain();
        Assert.NotNull(ground.Way(Vector3.Zero, new Vector3(6, 0, 0), false, []));
    }

    [Fact]
    public void ShutSteps_AreTriedAnewAroundOnePlaceOnly()
    {
        var ground = Corridor();
        ground.Shut(new Vector3(1.5f, 0, 0), new Vector3(6, 0, 0));
        ground.Shut(new Vector3(4.5f, 0, 0), new Vector3(6, 0, 0));
        ground.Unshut(new Vector3(0.75f, 0, 0), 2);
        Assert.NotNull(ground.Way(Vector3.Zero, new Vector3(3, 0, 0), false, []));
        Assert.Null(ground.Way(Vector3.Zero, new Vector3(6, 0, 0), false, []));
    }

    [Fact]
    public void StairNobodyLookedDown_IsTheNextStep_UntilItIsSeen()
    {
        // A landing up to x = 1.5, from which a stair two steps wide goes down along x.
        var known = new KnownGround((_, b) => b.X is >= -0.1f and <= 6 && b.Z is >= -0.1f and <= 0.8f);
        foreach (var x in new[] { 0, 0.75f, 1.5f })
        {
            known.Add(new Vector3(x, 0, 0));
            known.Add(new Vector3(x, 0, 0.75f));
        }
        known.Add(new Vector3(2.25f, -0.6f, 0));
        known.Add(new Vector3(2.25f, -0.6f, 0.75f));
        var onward = known.Onward(new Vector3(2.25f, -0.6f, 0));
        Assert.NotNull(onward);
        Assert.True(onward!.Value.stairs);
        Assert.Equal(3f, onward.Value.to.X);
        known.Explored(new Vector3(2.25f, -0.6f, 0));
        Assert.NotNull(known.Onward(new Vector3(2.25f, -0.6f, 0)));
        known.Explored(new Vector3(2.25f, -0.6f, 0));
        known.Explored(new Vector3(2.25f, -0.6f, 0));
        Assert.Null(known.Onward(new Vector3(2.25f, -0.6f, 0)));
    }

    private static KnownGround Corridor()
    {
        var ground = new KnownGround((_, b) => MathF.Abs(b.Z) < 0.4f);
        for (var x = 0f; x <= 6; x += KnownGround.Step)
        {
            ground.Add(new Vector3(x, 0, 0));
        }
        return ground;
    }
}
