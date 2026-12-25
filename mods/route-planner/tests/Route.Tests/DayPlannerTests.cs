using System.Diagnostics;
using Route.Planner.Thinking;

namespace Route.Tests;

/// <summary>Places on a flat floor: distances are straight lines, at one metre a second.</summary>
internal sealed class Floor
{
    private readonly List<(Piece piece, float x, float y)> _pieces = [];
    private readonly List<(float x, float y, float fromShip)> _doors = [];

    public Pace Pace { get; } = new() { Hands = 4, MetresPerSecond = 1, SecondsPerPiece = 1, SecondsPerDoor = 1, SecondsAtShip = 5 };

    public Floor Door(float x, float y, float fromShip)
    {
        _doors.Add((x, y, fromShip));
        return this;
    }

    public Floor Scrap(int value, float x, float y, float weight = 0, bool bothHands = false)
    {
        _pieces.Add((new Piece($"{value} at {x},{y}", value, weight, bothHands), x, y));
        return this;
    }

    public DayMap Map()
    {
        var between = new float[_pieces.Count, _pieces.Count];
        var toDoor = new float[_pieces.Count, _doors.Count];
        var fromDoor = new float[_doors.Count, _pieces.Count];
        for (var i = 0; i < _pieces.Count; i++)
        {
            for (var j = 0; j < _pieces.Count; j++)
            {
                between[i, j] = Far(_pieces[i].x, _pieces[i].y, _pieces[j].x, _pieces[j].y);
            }
            for (var d = 0; d < _doors.Count; d++)
            {
                toDoor[i, d] = fromDoor[d, i] = Far(_pieces[i].x, _pieces[i].y, _doors[d].x, _doors[d].y);
            }
        }
        return new DayMap([.. _pieces.Select(p => p.piece)], between, fromDoor, toDoor, [.. _doors.Select(d => d.fromShip)]);
    }

    public Standing AtShip(float seconds)
    {
        return new Standing { ToDoor = [.. _doors.Select(d => d.fromShip)], SecondsLeft = seconds };
    }

    public Standing InsideAt(float x, float y, float seconds, int free = 4, bool carrying = false, bool bothHands = false)
    {
        return new Standing
        {
            Inside = true,
            ToPiece = [.. _pieces.Select(p => Far(x, y, p.x, p.y))],
            ToDoor = [.. _doors.Select(d => Far(x, y, d.x, d.y))],
            FreeHands = free,
            Carrying = carrying,
            HoldsBothHands = bothHands,
            SecondsLeft = seconds,
        };
    }

    public DayPlan Plan(Standing now)
    {
        return DayPlanner.Plan(Map(), now, Pace);
    }

    private static float Far(float ax, float ay, float bx, float by)
    {
        return MathF.Sqrt(((ax - bx) * (ax - bx)) + ((ay - by) * (ay - by)));
    }
}

public class DayPlannerTests
{
    [Fact]
    public void NoScrap_StaysHome()
    {
        var floor = new Floor().Door(0, 0, 10);

        var plan = floor.Plan(floor.AtShip(1000));

        Assert.Empty(plan.Trips);
        Assert.Equal(0, plan.Value);
    }

    [Fact]
    public void PlentyOfTime_FetchesEverythingInLoadsOfFourHands()
    {
        var floor = new Floor().Door(0, 0, 10);
        for (var i = 0; i < 9; i++)
        {
            floor.Scrap(10 + i, i * 3, 5);
        }

        var plan = floor.Plan(floor.AtShip(10000));

        Assert.Equal(126, plan.Value);
        Assert.Equal(3, plan.Trips.Count);
        Assert.All(plan.Trips, t => Assert.InRange(t.Pieces.Count, 1, 4));
    }

    [Fact]
    public void PiecesOnALine_AreTakenInOrderOfTheWay()
    {
        var floor = new Floor().Door(0, 0, 10).Door(40, 0, 10).Scrap(10, 30, 0).Scrap(10, 10, 0).Scrap(10, 20, 0);

        var plan = floor.Plan(floor.InsideAt(0, 0, 1000));

        Assert.Equal([1, 2, 0], Assert.Single(plan.Trips).Pieces);
    }

    [Fact]
    public void TooFarToBeBackInTime_IsLeft()
    {
        var floor = new Floor().Door(0, 0, 10).Scrap(500, 100, 0).Scrap(5, 10, 0);

        var plan = floor.Plan(floor.AtShip(100));

        Assert.Equal(5, plan.Value);
        Assert.True(plan.Seconds <= 100);
    }

    [Fact]
    public void NoWayToAPiece_IsLeft()
    {
        var map = new DayMap([new Piece("behind a lock", 90, 0, false)], new float[1, 1], new[,] { { float.PositiveInfinity } }, new[,] { { float.PositiveInfinity } }, [10]);

        var plan = DayPlanner.Plan(map, new Standing { ToDoor = [10], SecondsLeft = 1000 }, new Floor().Pace);

        Assert.Empty(plan.Trips);
    }

    [Fact]
    public void TwoBothHandedPieces_AreTwoLoads()
    {
        var floor = new Floor().Door(0, 0, 10).Scrap(50, 5, 0, bothHands: true).Scrap(50, 6, 0, bothHands: true);

        var plan = floor.Plan(floor.AtShip(1000));

        Assert.Equal(100, plan.Value);
        Assert.Equal(2, plan.Trips.Count);
    }

    [Fact]
    public void ATwoHandedPiece_IsTheLastOfItsLoad()
    {
        // The two-handed one lies nearer the door.
        var floor = new Floor().Door(0, 0, 100).Scrap(50, 5, 0, bothHands: true).Scrap(50, 40, 0);

        var plan = floor.Plan(floor.AtShip(1000));

        Assert.Equal([1, 0], Assert.Single(plan.Trips).Pieces);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void WithATwoHandedPieceInHand_OnlyWhoSwapsItTakesASmallOneToo(bool swaps, int taken)
    {
        var floor = new Floor().Door(0, 0, 10).Scrap(50, 5, 0);
        floor.Pace.SwapsBothHanded = swaps;

        var plan = floor.Plan(floor.InsideAt(4, 0, 1000, free: 3, carrying: true, bothHands: true));

        Assert.Equal(taken, plan.Trips[0].Pieces.Count);
    }

    [Fact]
    public void FullHands_GoHomeBeforeTheNextLoad()
    {
        var floor = new Floor().Door(0, 0, 10).Scrap(50, 5, 0);

        var plan = floor.Plan(floor.InsideAt(5, 1, 1000, free: 0, carrying: true));

        Assert.Equal(2, plan.Trips.Count);
        Assert.Empty(plan.Trips[0].Pieces);
        Assert.Equal([0], plan.Trips[1].Pieces);
    }

    [Fact]
    public void HeavyPiece_IsPickedUpLastOnTheWayHome()
    {
        var floor = new Floor().Door(0, 0, 10).Scrap(40, 5, 0, weight: 0.5f).Scrap(40, 40, 0);

        var plan = floor.Plan(floor.AtShip(1000));

        Assert.Equal([1, 0], Assert.Single(plan.Trips).Pieces);
    }

    [Fact]
    public void ScrapByTheSecondDoor_GoesInByThatDoor()
    {
        var floor = new Floor().Door(0, 0, 10).Door(200, 0, 60).Scrap(40, 195, 0);

        var plan = floor.Plan(floor.AtShip(1000));

        Assert.Equal(1, Assert.Single(plan.Trips).Door);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmallFloors_ComeWithinAFewPercentOfTheBestPossible(bool swaps)
    {
        var random = new Random(7);
        var planned = 0;
        var possible = 0;
        for (var round = 0; round < 40; round++)
        {
            var floor = new Floor().Door(0, 0, 30).Door(random.Next(40, 120), random.Next(0, 80), random.Next(30, 120));
            floor.Pace.SwapsBothHanded = swaps;
            for (var i = 0; i < 6; i++)
            {
                floor.Scrap(random.Next(5, 90), random.Next(0, 120), random.Next(0, 80), random.Next(0, 4) * 0.1f, random.Next(4) == 0);
            }
            var now = floor.AtShip(random.Next(150, 500));

            var plan = floor.Plan(now);
            var best = Best(floor.Map(), now, floor.Pace);

            Assert.True(plan.Seconds <= now.SecondsLeft);
            Assert.True(plan.Value <= best);
            planned += plan.Value;
            possible += best;
        }
        Assert.True(planned >= possible * 0.97, $"{planned} of {possible}");
    }

    [Fact]
    public void AFullHouse_IsPlannedWithoutAHitch()
    {
        var random = new Random(3);
        var floor = new Floor().Door(0, 0, 40).Door(150, 60, 130);
        for (var i = 0; i < 35; i++)
        {
            floor.Scrap(random.Next(5, 90), random.Next(0, 160), random.Next(0, 90), random.Next(0, 4) * 0.1f, random.Next(4) == 0);
        }
        floor.Plan(floor.AtShip(1500));
        var watch = Stopwatch.StartNew();

        var plan = floor.Plan(floor.AtShip(1500));

        TestContext.Current.TestOutputHelper?.WriteLine($"{plan.Value} in {plan.Trips.Count} trips, {watch.ElapsedMilliseconds} ms");
        Assert.True(watch.ElapsedMilliseconds < 400, $"{watch.ElapsedMilliseconds} ms");
    }

    /// <summary>Tries every order, every door and every place to turn back.</summary>
    private static int Best(DayMap map, Standing now, Pace pace)
    {
        return From(-1, 0, pace.Hands, false, 0, 0);

        int From(int at, int taken, int free, bool both, float weight, float seconds)
        {
            var best = 0;
            for (var i = 0; i < map.Pieces.Count; i++)
            {
                var piece = map.Pieces[i];
                if ((taken & (1 << i)) != 0)
                {
                    continue;
                }
                if (free > 0 && !(both && (piece.BothHands || !pace.SwapsBothHanded)))
                {
                    var walk = at >= 0 ? map.Between[at, i] * (1 + weight) : In(i);
                    Try(i, walk, free - 1, both || piece.BothHands, weight + piece.Weight);
                }
                if (at >= 0)
                {
                    Try(i, Out(at, weight) + pace.SecondsAtShip + In(i), pace.Hands - 1, piece.BothHands, piece.Weight);
                }
            }
            return best;

            void Try(int i, float walk, int left, bool bothNow, float heavy)
            {
                var then = seconds + walk + pace.SecondsPerPiece;
                if (then + Out(i, heavy) <= now.SecondsLeft)
                {
                    best = Math.Max(best, map.Pieces[i].Value + From(i, taken | (1 << i), left, bothNow, heavy, then));
                }
            }
        }

        float In(int piece)
        {
            return Enumerable.Range(0, map.Doors).Min(d => map.ShipToDoor[d] + map.DoorToPiece[d, piece]) + pace.SecondsPerDoor;
        }

        float Out(int piece, float weight)
        {
            return (Enumerable.Range(0, map.Doors).Min(d => map.ShipToDoor[d] + map.PieceToDoor[piece, d]) * (1 + weight)) + pace.SecondsPerDoor;
        }
    }
}
