using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

/// <summary>Something slow and deadly comes straight after the player: it is never to stand between them and the way out.</summary>
public class SlowOnesTests
{
    [Fact]
    public void FarFromTheWayHome_WorkGoesOn()
    {
        var known = Corridor(-30, 30, Blob(29));
        Assert.Equal(Deed.Take, Explorer.Next(With(known, KnownTests.Piece(1, -10, 0)), At(-15)).Deed);
    }

    [Fact]
    public void NearTheWayHome_TheRoundEnds()
    {
        var known = Corridor(-30, 30, Blob(0));
        var act = Explorer.Next(With(known, KnownTests.Piece(1, -12, 0)), At(-10));
        Assert.Equal((Deed.GoOut, false), (act.Deed, act.Forced));
        Assert.True(act.Passes);
    }

    [Fact]
    public void JustOutsideItsReach_ThePieceOnTheWayHomeIsTaken()
    {
        var known = Corridor(-30, 30, Blob(0));
        Assert.Equal(Deed.Take, Explorer.Next(With(known, KnownTests.Piece(1, -14, 0)), At(-12)).Deed);
    }

    [Fact]
    public void APieceBehindIt_IsLeft()
    {
        var known = Corridor(-30, 30, Blob(10));
        Assert.NotEqual(1, Explorer.Next(With(known, KnownTests.Piece(1, 25, 0)), At(-15)).Thing?.Id);
    }

    [Fact]
    public void InTheWayOut_ItIsDrawnIntoTheHall()
    {
        // The way out lies at the left end of a corridor that opens into a wide hall on the right.
        var ground = Hall();
        ground.Look(new Sight(new Vector3(0, 1.6f, 0), Vector3.UnitX, 360), [Blob(-8), Exit(-28)], 0, _ => true, (_, _) => true);
        var act = Explorer.Next(ground, At(5));
        Assert.Equal((Deed.Hide, false), (act.Deed, act.Forced));
        Assert.Contains("draws it", act.Why);
    }

    [Fact]
    public void BehindAWall_ItIsNoDanger()
    {
        var known = new Known((a, b) => a.Z > 0 == b.Z > 0);
        for (var x = -20f; x < 20; x += 0.75f)
        {
            known.Ground.Add(new Vector3(x, 0, 1));
            known.Ground.Add(new Vector3(x, 0, -1));
        }
        var way = known.Ground.From(new Vector3(-19, 0, 1), false, [new Danger("Blob", new Vector3(0, 0, -1), 9, 60, walks: true)]);
        Assert.Equal(way.Walk(new Vector3(19, 0, 1)), way.To(new Vector3(19, 0, 1)));
    }

    private static Known With(Known known, Thing thing)
    {
        known.Look(new Sight(new Vector3(0, 1.6f, 0), Vector3.UnitX, 360), known.Things.Append(thing).ToList(), 0, _ => true, (_, _) => true);
        return known;
    }

    private static Self At(float x)
    {
        return new Self { Place = new Vector3(x, 0, 0) };
    }

    private static Thing Blob(float x)
    {
        return new Thing(5, Sort.Monster, "Blob", new Vector3(x, 0, 0), 60);
    }

    private static Thing Exit(float x)
    {
        return new Thing(9, Sort.Exit, "exit 0", new Vector3(x, 0, 0), 60);
    }

    private static Known Corridor(float from, float to, params Thing[] things)
    {
        var known = new Known((_, b) => MathF.Abs(b.Z) < 1.2f && b.X >= from && b.X <= to);
        for (var x = from; x <= to; x += 0.75f)
        {
            for (var z = -0.75f; z < 1; z += 0.75f)
            {
                known.Ground.Add(new Vector3(x, 0, z));
            }
        }
        known.Look(new Sight(new Vector3(0, 1.6f, 0), Vector3.UnitX, 360), things.Append(Exit(from + 1)), 0, _ => true, (_, _) => true);
        return known;
    }

    private static Known Hall()
    {
        var known = new Known((_, b) => b.X < 0 ? MathF.Abs(b.Z) < 1.2f && b.X >= -30 : MathF.Abs(b.Z) <= 20 && b.X <= 40);
        for (var x = -30f; x <= 40; x += 0.75f)
        {
            for (var z = -20.25f; z <= 20.5f; z += 0.75f)
            {
                if (x >= 0 ? MathF.Abs(z) <= 20 : MathF.Abs(z) < 1)
                {
                    known.Ground.Add(new Vector3(x, 0, z));
                }
            }
        }
        return known;
    }
}
