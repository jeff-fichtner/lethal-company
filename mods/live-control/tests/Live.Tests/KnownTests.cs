using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

/// <summary>The player knows what it has seen, scanned or heard, and decides from that alone.</summary>
public class KnownTests
{
    private const float Tall = 1.6f;

    // Two rooms side by side, each 12 m square, with an opening in the wall between them.
    private const float Wall = 6.4f;

    private static readonly Func<Vector3, bool> Bright = _ => true;
    private static readonly Func<Vector3, bool> Dark = _ => false;

    [Fact]
    public void WhatLiesBehindTheBack_StaysUnknown()
    {
        var known = Room();
        known.Look(new Sight(new Vector3(0, Tall, 0), Vector3.UnitX, 90), [Piece(1, -3, 0)], 0, Bright, Clear);
        Assert.Empty(known.Things);
    }

    [Fact]
    public void WhatLiesBehindAWall_StaysUnknown()
    {
        var known = Room();
        known.Look(new Sight(new Vector3(0, Tall, 0), Vector3.UnitX, 90), [Piece(1, 9, 0), Piece(2, 4, 0)], 0, Bright, Clear);
        Assert.Equal([2], known.Things.Select(t => t.Id));
    }

    [Fact]
    public void WhatLiesInTheDark_IsSeenFromCloseByOnly()
    {
        var known = Room();
        known.Look(new Sight(new Vector3(-5, Tall, 0), Vector3.UnitX, 90), [Piece(1, 5, 0), Piece(2, 0, 0)], 0, Dark, Clear);
        Assert.Equal([2], known.Things.Select(t => t.Id));
    }

    [Fact]
    public void WorthOfAPiece_IsUnknownUntilScanned()
    {
        var known = Room();
        var piece = Piece(1, 4, 0);
        piece.Worth = 90;
        known.Look(new Sight(new Vector3(0, Tall, 0), Vector3.UnitX, 90), [piece], 0, Bright, Clear);
        Assert.Null(known.Find(1)!.Worth);
        known.Scanned(1, 90);
        Assert.Equal(90, known.Find(1)!.Worth);
    }

    [Fact]
    public void ScanOfAPieceNotSeen_TellsNothing()
    {
        var known = Room();
        known.Scanned(1, 90);
        Assert.Empty(known.Things);
    }

    [Fact]
    public void MovedPiece_IsRememberedWhereItWasSeen_AndForgottenOnceMissed()
    {
        var known = Room();
        var piece = Piece(1, 4, 0);
        var sight = new Sight(new Vector3(0, Tall, 0), Vector3.UnitX, 90);
        known.Look(sight, [piece], 0, Bright, Clear);
        piece.Place = new Vector3(20, 0, 0);
        known.Look(new Sight(new Vector3(0, Tall, 0), -Vector3.UnitX, 90), [piece], 1, Bright, Clear);
        Assert.Equal(4, known.Find(1)!.Place.X);
        for (var i = 0; i < 3; i++)
        {
            known.Look(sight, [piece], 2 + i, Bright, Clear);
        }
        Assert.Null(known.Find(1));
    }

    [Fact]
    public void HeardMonster_IsKnownRoughly_AndNotFromFarAway()
    {
        var known = Room();
        var monster = new Thing(7, Sort.Monster, "Crawler", new Vector3(10.4f, 0, 1.2f), 25);
        Assert.False(known.Hear(monster, 8, Vector3.Zero, 0));
        Assert.Empty(known.Things);
        Assert.True(known.Hear(monster, 20, Vector3.Zero, 0));
        Assert.NotEqual(monster.Place, known.Find(7)!.Place);
        Assert.True(known.Find(7)!.Heard);
    }

    [Theory]
    [InlineData("Bunker Spider", 0)]
    [InlineData("Jester", 2)]
    public void HeardMonster_TellsWhatItDoes_ByItsMusicOnly(string name, int told)
    {
        var known = Room();
        known.Hear(new Thing(7, Sort.Monster, name, new Vector3(10, 0, 1), 25) { Doing = 2 }, 20, Vector3.Zero, 0);
        Assert.Equal(told, known.Find(7)!.Doing);
    }

    [Fact]
    public void ThingBehindAShutDoor_StaysUnknown_AndTheDoorIsSeen()
    {
        var known = Room();
        var door = new Thing(1, Sort.Door, "door", new Vector3(4, Tall, 0), 25);
        var piece = new Thing(2, Sort.Scrap, "bolt", new Vector3(5, Tall, 0), 16);
        // What stands between the eye and both is the door.
        known.Look(new Sight(new Vector3(0, Tall, 0), Vector3.UnitX, 90), [door, piece], 0, Bright, (thing, _, _) => thing.Sort == Sort.Door);
        Assert.NotNull(known.Find(1));
        Assert.Null(known.Find(2));
    }

    [Fact]
    public void WayAndExploring_StayOnSeenGround()
    {
        var known = Room();
        See(known, -5.25f, 6);
        Assert.Null(known.Ground.Way(Vector3.Zero, new Vector3(9, 0, 0), false, []));
        var opening = Assert.Single(known.Ground.Openings());
        Assert.InRange(opening.place.X, 5, 6.1f);
        See(known, 6, 12);
        Assert.NotNull(known.Ground.Way(Vector3.Zero, new Vector3(9, 0, 0), false, []));
    }

    [Fact]
    public void StepBeyondSeenGround_IsTheFurthestAskedAbout()
    {
        var asked = new List<Vector3>();
        var known = new Known((from, to) =>
        {
            asked.Add(to);
            return Open(from, to);
        });
        See(known, -5.25f, 6);
        known.Ground.Openings();
        known.Ground.Way(Vector3.Zero, new Vector3(-5, 0, 5), false, []);
        Explorer.Next(known, new Self());
        Assert.All(asked, place => Assert.True(place.X <= 6 + KnownGround.Step + 0.01f));
    }

    /// <summary>
    /// Two facilities that look the same from where the player has been, and differ in everything it hasn't seen: at
    /// every point of its walk it does the same in both.
    /// </summary>
    [Fact]
    public void FacilitiesThatDifferOnlyInWhatIsUnseen_GetTheSameDeeds()
    {
        var seen = new[] { Piece(1, 4, 3), new Thing(9, Sort.Exit, "exit 0", new Vector3(-5, 0, 0), 30) };
        var treasure = seen.Concat([Piece(2, 9, 0), Piece(3, 10, 4)]).ToList();
        var trap = seen.Concat([new Thing(4, Sort.Monster, "Crawler", new Vector3(8, 0, 4), 25), new Thing(5, Sort.Trap, "mine", new Vector3(8, 0, 3), 9)]).ToList();
        Assert.Equal(Walk(treasure), Walk(trap));

        static List<string> Walk(List<Thing> there)
        {
            var known = Room();
            See(known, -5.25f, 6);
            var deeds = new List<string>();
            foreach (var (place, ahead) in new[] { (new Vector3(-4, 0, -3), Vector3.UnitX), (new Vector3(0, 0, 4), Vector3.UnitZ), (new Vector3(-2, 0, 3), Vector3.UnitX) })
            {
                known.Look(new Sight(place + new Vector3(0, Tall, 0), ahead, 90), there, deeds.Count, Bright, Clear);
                deeds.Add(Explorer.Next(known, new Self { Place = place, Now = deeds.Count, Inside = true }).ToString());
            }
            return deeds;
        }
    }

    [Fact]
    public void Decisions_HaveNoWayToTheGame()
    {
        var used = typeof(Explorer).Assembly.GetReferencedAssemblies().Select(a => a.Name);
        Assert.DoesNotContain(used, name => name!.StartsWith("UnityEngine") || name.StartsWith("Assembly-CSharp"));
        var parameters = typeof(Explorer).GetMethods().Where(m => m.DeclaringType == typeof(Explorer)).SelectMany(m => m.GetParameters());
        Assert.All(parameters, p => Assert.Contains(p.ParameterType, new[] { typeof(Known), typeof(Self), typeof(float), typeof(Vector3) }));
    }

    internal static Known Room()
    {
        return new Known(Open);
    }

    internal static void See(Known known, float from, float to)
    {
        for (var x = from; x <= to; x += KnownGround.Step)
        {
            for (var z = -5.25f; z <= 5.25f; z += KnownGround.Step)
            {
                known.Ground.Add(new Vector3(x, 0, z));
            }
        }
    }

    internal static Thing Piece(int id, float x, float z)
    {
        return new Thing(id, Sort.Scrap, "bolt", new Vector3(x, 0, z), 16);
    }

    private static bool Clear(Vector3 from, Vector3 to)
    {
        // The opening is 3 m wide and lies at the far end of the wall.
        if ((from.X < Wall) == (to.X < Wall))
        {
            return true;
        }
        var part = (Wall - from.X) / (to.X - from.X);
        return Vector3.Lerp(from, to, part).Z is > -5.6f and < -2.6f;
    }

    private static bool Open(Vector3 from, Vector3 to)
    {
        return Clear(from, to) && to.X is > -5.6f and < 12.4f && MathF.Abs(to.Z) < 5.6f;
    }
}
