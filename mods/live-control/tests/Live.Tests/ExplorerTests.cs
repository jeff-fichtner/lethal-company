using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

public class ExplorerTests
{
    [Fact]
    public void PieceInSight_IsTaken()
    {
        var act = Explorer.Next(Facility(KnownTests.Piece(1, 3, 3)), new Self());
        Assert.Equal((Deed.Take, 1), (act.Deed, act.Thing!.Id));
    }

    [Fact]
    public void WithoutAPiece_TheOpeningIsNext()
    {
        Assert.Equal(Deed.Explore, Explorer.Next(Facility(), new Self()).Deed);
    }

    [Fact]
    public void FullHands_GoOut()
    {
        Assert.Equal(Deed.GoOut, Explorer.Next(Facility(KnownTests.Piece(1, 3, 3)), new Self { FreeSlots = 0 }).Deed);
    }

    [Fact]
    public void LateInTheDay_GoesOut()
    {
        Assert.Equal(Deed.GoOut, Explorer.Next(Facility(KnownTests.Piece(1, 3, 3)), new Self { DayPart = 0.6f }).Deed);
    }

    [Fact]
    public void PieceForBothHands_WaitsUntilNothingElseIsLeft()
    {
        var big = KnownTests.Piece(1, 1, 1);
        big.TwoHanded = true;
        Assert.Equal(Deed.Explore, Explorer.Next(Facility(big), new Self()).Deed);
        Assert.Equal(2, Explorer.Next(Facility(big, KnownTests.Piece(2, 4, 4)), new Self()).Thing!.Id);
    }

    [Fact]
    public void GoodLoad_GoesAboardBeforeLookingFurther()
    {
        Assert.Equal(Deed.Explore, Explorer.Next(Facility(), new Self { Load = 64, FreeSlots = 3 }).Deed);
        Assert.Equal(Deed.GoOut, Explorer.Next(Facility(), new Self { Load = 114, FreeSlots = 3 }).Deed);
        Assert.Equal(Deed.Take, Explorer.Next(Facility(KnownTests.Piece(2, 4, 4)), new Self { Load = 114, FreeSlots = 3 }).Deed);
    }

    [Fact]
    public void PieceBesideAHoardingBug_IsLeft()
    {
        var bug = new Thing(5, Sort.Monster, "Hoarding bug", new Vector3(4, 0, 4), 25);
        Assert.NotEqual(Deed.Take, Explorer.Next(Facility(KnownTests.Piece(1, 3, 3), bug), new Self()).Deed);
    }

    [Theory]
    [InlineData("Crawler", 0, Deed.GoOut)]
    [InlineData("Spring", 0, Deed.Stare)]
    [InlineData("Flowerman", 0, Deed.Glance)]
    [InlineData("Nutcracker", 1, Deed.Freeze)]
    [InlineData("Jester", 1, Deed.GoOut)]
    [InlineData("Hoarding bug", 0, null)]
    public void EachMonster_GetsItsAnswer(string name, int doing, Deed? expected)
    {
        var monster = new Thing(5, Sort.Monster, name, new Vector3(5, 0, 0), 25) { Doing = doing };
        Assert.Equal(expected, Explorer.Alarm(Facility(monster), new Self())?.Deed);
    }

    [Fact]
    public void MonsterWithoutAKnownWayOut_IsHiddenFrom()
    {
        var known = Facility(new Thing(5, Sort.Monster, "Crawler", new Vector3(5, 0, 0), 25));
        known.Forget(9);
        var act = Explorer.Alarm(known, new Self())!;
        Assert.Equal(Deed.Hide, act.Deed);
        Assert.True(act.Place!.Value.X < 0);
    }

    [Fact]
    public void WayAroundAMine_KeepsClearOfIt()
    {
        var known = Facility(new Thing(5, Sort.Trap, "mine", new Vector3(0, 0, 0), 9));
        var way = known.Ground.Way(new Vector3(-5, 0, 0), new Vector3(5, 0, 0), false, Explorer.Dangers(known, 0))!;
        Assert.All(way, corner => Assert.True(corner.Length() > 1.8f));
    }

    [Fact]
    public void ShutDoor_IsOpenedThoughItsMiddleHangsHighAboveTheFloor()
    {
        var door = new Thing(6, Sort.Door, "door", new Vector3(3, 1.7f, 1), 25);
        Assert.Equal(Deed.OpenDoor, Explorer.Next(Facility(door), new Self()).Deed);
    }

    [Fact]
    public void NarrowStairs_AreAWayOn()
    {
        var known = new KnownGround((_, b) => b.X is >= 0 and <= 9 && b.Z is >= 0 and <= 1.4f);
        for (var x = 0f; x <= 4.5f; x += 0.75f)
        {
            known.Add(new Vector3(x, MathF.Max(0, x - 2), 0));
            known.Add(new Vector3(x, MathF.Max(0, x - 2), 0.75f));
        }
        Assert.Contains(known.Openings(), o => o.stairs && o.place.X > 3);
    }

    [Fact]
    public void PassageSeenInto_GoesBeforeANookOfTheSameWidth()
    {
        // A hall along x, with a niche on one side near the player and a passage on the other, further on.
        var known = new Known((_, b) => (MathF.Abs(b.Z) <= 2.3f && b.X is >= -0.1f and <= 15.1f) || (b.Z < 0 && MathF.Abs(b.X - 3) < 1.2f) || (b.Z > 0 && MathF.Abs(b.X - 9) < 1.2f));
        for (var x = 0f; x <= 15; x += KnownGround.Step)
        {
            for (var z = -2.25f; z <= 2.25f; z += KnownGround.Step)
            {
                known.Ground.Stand(new Vector3(x, 0, z));
            }
        }
        var self = new Self { Place = new Vector3(3, 0, 0), Inside = true };
        Assert.True(Explorer.Next(known, self).Place!.Value.Z < 0);
        known.Ground.Into(new Vector3(9, 0, 3), 12);
        known.Ground.Into(new Vector3(3, 0, -3), 1);
        Assert.True(Explorer.Next(known, self).Place!.Value.Z > 0);
    }

    [Fact]
    public void Apparatus_IsFetchedAtOnce_ThoughNoScanTellsItsWorth()
    {
        var big = new Thing(1, Sort.Scrap, "Apparatus", new Vector3(1, 0, 1), 16) { TwoHanded = true };
        var known = Facility(big);
        known.Scanned(1, 0);
        Assert.Equal((Deed.Take, 1), (Explorer.Next(known, new Self()).Deed, Explorer.Next(known, new Self()).Thing!.Id));
    }

    [Theory]
    [InlineData(1.2f)]
    [InlineData(2.4f)]
    public void PieceOnAShelf_IsTaken(float height)
    {
        var piece = new Thing(1, Sort.Scrap, "bolt", new Vector3(3, height, 3), 16);
        Assert.Equal(Deed.Take, Explorer.Next(Facility(piece), new Self()).Deed);
    }

    [Fact]
    public void OpenedGate_LeadsOn_ThoughAllAroundItWasExplored()
    {
        // A hall along x that a gate ends at x = 4.5.
        var open = false;
        var known = new Known((_, b) => MathF.Abs(b.Z) <= 1.6f && b.X >= -0.1f && (b.X <= 4.6f || open));
        for (var x = 0f; x <= 4.5f; x += KnownGround.Step)
        {
            for (var z = -1.5f; z <= 1.5f; z += KnownGround.Step)
            {
                known.Ground.Stand(new Vector3(x, 0, z));
            }
        }
        var gate = new Thing(1, Sort.Gate, "f2", new Vector3(5, 3.6f, 0), 14);
        known.Look(new Sight(new Vector3(0, 1.6f, 0), Vector3.UnitX, 85), [gate], 0, _ => true, (_, _) => true);
        known.Ground.Explored(new Vector3(4.5f, 0, 0));
        Assert.Empty(known.Ground.Openings());
        open = true;
        known.Opened(known.Find(1)!);
        Assert.Contains(known.Ground.Openings(), o => o.place.X > 4);
        Assert.Equal(Deed.Explore, Explorer.Next(known, new Self { Place = Vector3.Zero, Inside = true }).Deed);
    }

    [Fact]
    public void ShutGate_SendsOneAboardForItsCode_WhileThereIsTimeForIt()
    {
        var known = Facility(new Thing(1, Sort.Gate, "f2", new Vector3(5, 3.6f, 3), 14));
        Assert.Equal(Deed.GoOut, Explorer.Next(known, new Self { DayPart = 0.2f }).Deed);
        Assert.Equal(Deed.Explore, Explorer.Next(known, new Self { DayPart = 0.42f }).Deed);
        Assert.Equal(Deed.Explore, Explorer.Next(known, new Self { DayPart = 0.2f, TypesCodes = false }).Deed);
    }

    private static Known Facility(params Thing[] things)
    {
        var known = KnownTests.Room();
        KnownTests.See(known, -5.25f, 6);
        var exit = new Thing(9, Sort.Exit, "exit 0", new Vector3(-5, 0, 0), 60);
        foreach (var side in new[] { Vector3.UnitX, -Vector3.UnitX })
        {
            known.Look(new Sight(new Vector3(0.5f, 1.6f, 0), side, 178), things.Append(exit), 0, _ => true, (_, _) => true);
        }
        return known;
    }
}
