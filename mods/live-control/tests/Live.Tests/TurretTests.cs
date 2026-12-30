using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

/// <summary>A turret shoots along a corridor across the room: X from 4 to 8, all along Z up to 3.</summary>
public class TurretTests
{
    [Fact]
    public void AimedAt_ThePlayerRunsToTheNearestCover()
    {
        var act = Explorer.Next(Room(doing: 1), new Self { Place = new Vector3(5, 0, 0) });
        Assert.Equal(Deed.Hide, act.Deed);
        Assert.InRange(act.Place!.Value.X, 1.5f, 3.9f);
    }

    [Fact]
    public void APieceBehindTheLineOfFire_IsReachedAroundIt()
    {
        var known = Room(doing: 0);
        var way = known.Ground.Way(Vector3.Zero, new Vector3(11, 0, 0), false, Explorer.Dangers(known, 0))!;
        Assert.Contains(way, corner => corner.Z >= 3);
        Assert.DoesNotContain(way, corner => Fire(corner));
    }

    [Fact]
    public void InTheLineOfFire_TheRestOfItIsNoSaferWay()
    {
        var known = Room(doing: 0);
        var from = new Vector3(6, 0, -3);
        var to = new Vector3(6, 0, 2);
        var ground = known.Ground.From(from, false, Explorer.Dangers(known, 0));
        Assert.True(ground.To(to) > Vector3.Distance(from, to) + 10);
    }

    [Fact]
    public void APieceInTheLineOfFire_IsTakenWhereCoverIsNear()
    {
        var known = Room(doing: 0);
        known.Marked(KnownTests.Piece(1, 6, 0), 0);
        Assert.Equal(1, Explorer.Next(known, new Self()).Thing?.Id);
    }

    [Fact]
    public void APieceDeepInTheLineOfFire_IsLeft()
    {
        var known = Room(doing: 0, fire: place => place.X > 2);
        known.Marked(KnownTests.Piece(1, 9, 0), 0);
        Assert.NotEqual(1, Explorer.Next(known, new Self()).Thing?.Id);
    }

    private static bool Fire(Vector3 place)
    {
        return place.X > 4 && place.X < 8 && place.Z < 3;
    }

    private static Known Room(int doing, Func<Vector3, bool>? fire = null)
    {
        var known = new Known((_, b) => b.X is >= -3 and <= 12 && MathF.Abs(b.Z) <= 6);
        for (var x = -3f; x <= 12; x += 0.75f)
        {
            for (var z = -6f; z <= 6; z += 0.75f)
            {
                known.Ground.Add(new Vector3(x, 0, z));
            }
        }
        var turret = new Thing(5, Sort.Trap, "turret", new Vector3(6, 1, -5), 60) { Doing = doing, Covers = fire ?? Fire };
        var exit = new Thing(9, Sort.Exit, "exit 0", new Vector3(-2, 0, 0), 60);
        known.Look(new Sight(new Vector3(0, 1.6f, 0), Vector3.UnitX, 360), [turret, exit], 0, _ => true, (_, _) => true);
        return known;
    }
}
