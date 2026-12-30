using System.Diagnostics;
using System.Numerics;
using Live.Tools.Thinking;
using Route.Guide.Thinking;
using Route.Planner.Thinking;

namespace Route.Tests;

/// <summary>An open floor inside and open ground outside, with nothing between two places but a wall where one is put.</summary>
internal sealed class OpenFloor : IGround
{
    public const float Below = -200;

    /// <summary>No way leads between places on different sides of this x inside.</summary>
    public float? WallAt { get; set; }

    /// <summary>From these places outside, only a ladder leads on, which takes a free hand.</summary>
    public IReadOnlyList<Vector3> LadderOnlyFrom { get; set; } = [];

    /// <summary>The player is in the air: no way leads from this place.</summary>
    public Vector3? InTheAir { get; set; }

    public IReadOnlyList<Vector3>? Way(Vector3 from, Vector3 to, bool bothHands)
    {
        var walled = WallAt != null && from.X < WallAt != to.X < WallAt && from.Y < -80;
        var climbs = bothHands && LadderOnlyFrom.Contains(from) && to.Y > -80;
        return from.Y > -80 != to.Y > -80 || walled || climbs || from == InTheAir ? null : [from, to];
    }

    public static Vector3 In(float x, float z = 0)
    {
        return new Vector3(x, Below, z);
    }
}

public class GuideTests
{
    private static readonly Pace Pace = new() { MetresPerSecond = 3.5f, SecondsPerPiece = 2, SecondsPerDoor = 4, SecondsAtShip = 15 };
    private static readonly DoorPair Main = new(0, new Vector3(0, 0, 50), OpenFloor.In(0));
    private static readonly DoorPair Fire = new(1, new Vector3(0, 0, 60), OpenFloor.In(100));

    public static TheoryData<string> Mazes => [.. RecordedMaze.Names];

    private static Scene Aboard(Level level, params Thing[] things)
    {
        return new Scene { Me = level.Ship, Aboard = true, Things = things, Hands = 4, FreeHands = 4, SecondsLeft = 400 };
    }

    [Fact]
    public void WithAPieceForBothHands_TheCourseLeavesByTheDoorThatNeedsNoLadder()
    {
        var level = new Level(Vector3.Zero, [Main, Fire], null, [], []);
        var bottles = new Thing(1, OpenFloor.In(10), new Piece("Bottles", 48, 0.18f, true));
        var ground = new OpenFloor { LadderOnlyFrom = [Main.Outside] };

        var course = new Guide.Thinking.Guide(ground, Pace).Update(Aboard(level, bottles), level)!;

        Assert.Equal(1, course.Legs.Single(l => l.To == Stop.WayOut).Door!.Number);
    }

    [Fact]
    public void WhereNoDoorLeadsHomeWithBothHandsFull_SuchAPieceIsLeft()
    {
        var level = new Level(Vector3.Zero, [Main, Fire], null, [], []);
        var bottles = new Thing(1, OpenFloor.In(10), new Piece("Bottles", 48, 0.18f, true));
        var flask = new Thing(2, OpenFloor.In(12), new Piece("Flask", 17, 0.1f, false));
        var ground = new OpenFloor { LadderOnlyFrom = [Main.Outside, Fire.Outside] };

        var course = new Guide.Thinking.Guide(ground, Pace).Update(Aboard(level, bottles, flask), level)!;

        Assert.Equal([flask], course.Errand.Things);
    }

    [Fact]
    public void WhereTheDoorThatLeadsHomeCantBeReachedFromThePiece_ItIsLeft()
    {
        var level = new Level(Vector3.Zero, [Main, Fire], null, [], []);
        var bottles = new Thing(1, OpenFloor.In(10), new Piece("Bottles", 48, 0.18f, true));
        var flask = new Thing(2, OpenFloor.In(12), new Piece("Flask", 17, 0.1f, false));
        var ground = new OpenFloor { LadderOnlyFrom = [Main.Outside], WallAt = 50 };

        var course = new Guide.Thinking.Guide(ground, Pace).Update(Aboard(level, bottles, flask), level)!;

        Assert.Equal([flask], course.Errand.Things);
    }

    [Theory]
    [MemberData(nameof(Mazes))]
    public void InARecordedMaze_TheCourseLeadsFromThePlayerThroughEveryStopToTheShip(string name)
    {
        var maze = RecordedMaze.Load(name);
        var follower = new Follower(maze, maze.Level, maze.Things, Pace, 450);

        var course = follower.Guide.Update(follower.Scene(), maze.Level)!;

        Assert.Equal(Stop.WayIn, course.Legs[0].To);
        Assert.Equal([Stop.WayOut, Stop.Ship], course.Legs.TakeLast(2).Select(l => l.To));
        Assert.InRange(course.Legs.Count, 4, 7);
        var at = maze.Level.Ship;
        foreach (var leg in course.Legs)
        {
            Assert.Equal(at, leg.Walk.Corners[0]);
            var end = leg.Walk.Corners[^1];
            at = leg.To == Stop.WayIn ? leg.Door!.Inside : leg.To == Stop.WayOut ? leg.Door!.Outside : end;
            Assert.True(leg.Thing == null || leg.Thing.At == end);
        }
        Assert.Equal(maze.Level.Ship, at);
        Assert.True(course.Seconds <= 450);
    }

    [Theory]
    [MemberData(nameof(Mazes))]
    public void InARecordedMaze_WhoFollowsTheLineBringsHomeWhatWasPlannedInTime(string name)
    {
        var maze = RecordedMaze.Load(name);
        var follower = new Follower(maze, maze.Level, maze.Things, Pace, 450);

        follower.FollowTheDay();

        TestContext.Current.TestOutputHelper?.WriteLine($"{name}: planned {follower.FirstPlan}, brought {follower.Brought} of {maze.Things.Sum(t => t.Piece.Value)}; {follower.Guide.Plans} plans, {follower.Events} events");
        Assert.True(follower.Aboard);
        Assert.Empty(follower.Hands);
        Assert.True(follower.FirstPlan > 0);
        Assert.True(follower.Brought >= follower.FirstPlan * 0.8, $"brought {follower.Brought} of {follower.FirstPlan}");
        // The line stays put between two things that happen, but for the few times the day gets too short for the plan.
        Assert.InRange(follower.Guide.Plans, 1, follower.Events + 5);
    }

    [Fact]
    public void WhileThePlayerWalks_TheErrandStandsAndTheLineStartsAtThePlayer()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        Thing[] things = [Scrap(1, 20, OpenFloor.In(30))];
        var first = guide.Update(Inside(OpenFloor.In(0), things), level)!;

        var later = guide.Update(Inside(OpenFloor.In(10), things), level)!;

        Assert.Same(first.Errand, later.Errand);
        Assert.Equal(1, guide.Plans);
        Assert.Equal(OpenFloor.In(10), later.Legs[0].Walk.Corners[0]);
        Assert.Equal(20, later.Legs[0].Walk.Metres);
    }

    [Fact]
    public void GoingFarAnotherWay_IsPlannedAnew()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        Thing[] things = [Scrap(1, 20, OpenFloor.In(30))];
        guide.Update(Inside(OpenFloor.In(0), things), level);

        guide.Update(Inside(OpenFloor.In(-10), things), level);
        Assert.Equal(1, guide.Plans);
        guide.Update(Inside(OpenFloor.In(-16), things), level);

        Assert.Equal(2, guide.Plans);
    }

    [Fact]
    public void APieceSomebodyElseTook_IsNoLongerOnTheCourse()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        Thing[] things = [Scrap(1, 20, OpenFloor.In(30)), Scrap(2, 20, OpenFloor.In(60))];
        guide.Update(Inside(OpenFloor.In(0), things), level);

        var course = guide.Update(Inside(OpenFloor.In(0), things[1..]), level)!;

        Assert.Equal([2], course.Errand.Things.Select(t => t.Id));
    }

    [Fact]
    public void APieceThatLandedElsewhere_IsGoneToWhereItLies()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        guide.Update(Inside(OpenFloor.In(0), [Scrap(1, 20, OpenFloor.In(30))]), level);

        var course = guide.Update(Inside(OpenFloor.In(0), [Scrap(1, 20, OpenFloor.In(30, 9))]), level)!;

        Assert.Equal(OpenFloor.In(30, 9), course.Legs[0].Walk.Corners[^1]);
    }

    [Fact]
    public void WhileThePlayerWalks_OnlyTheFirstWalkIsLookedForAgain()
    {
        var maze = RecordedMaze.Load("offense-17775179");
        var follower = new Follower(maze, maze.Level, maze.Things, Pace, 450);
        var course = follower.Guide.Update(follower.Scene(), maze.Level)!;

        var later = follower.Guide.Update(follower.Scene(), maze.Level)!;

        Assert.True(course.Legs.Count > 3);
        Assert.NotSame(course.Legs[0].Walk, later.Legs[0].Walk);
        Assert.Equal(course.Legs.Skip(1).Select(l => l.Walk), later.Legs.Skip(1).Select(l => l.Walk));
    }

    [Fact]
    public void OutsideWithScrapInHand_TheCourseGoesToTheShip()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        var scene = new Scene { Me = new Vector3(0, 0, 49), Things = [Scrap(1, 90, OpenFloor.In(5))], Hands = 4, FreeHands = 3, Carrying = true, SecondsLeft = 400 };

        var course = guide.Update(scene, level)!;

        Assert.Equal([Stop.Ship], course.Legs.Select(l => l.To));
    }

    [Fact]
    public void AboardWithNothingLeftToFetch_ThereIsNoLine()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);

        var course = guide.Update(new Scene { Me = level.Ship, Aboard = true, Hands = 4, FreeHands = 4, SecondsLeft = 400 }, level)!;

        Assert.Empty(course.Legs);
    }

    [Fact]
    public void WhenTheDayGetsTooShortForAPiece_TheCourseTurnsHome()
    {
        var level = At([Main]);
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        Thing[] things = [Scrap(1, 90, OpenFloor.In(70))];
        Assert.Equal(Stop.Scrap, guide.Update(Inside(OpenFloor.In(0), things), level)!.Legs[0].To);

        var course = guide.Update(Inside(OpenFloor.In(0), things, seconds: 30), level)!;

        Assert.Equal([Stop.WayOut, Stop.Ship], course.Legs.Select(l => l.To));
    }

    [Fact]
    public void ThroughTheShaft_TheCourseTakesTheElevatorBothWays()
    {
        var level = At([Main], new Lift(OpenFloor.In(10), OpenFloor.In(200)));
        var guide = new Guide.Thinking.Guide(new OpenFloor { WallAt = 100 }, Pace);

        var course = guide.Update(Inside(OpenFloor.In(0), [Scrap(1, 90, OpenFloor.In(220))]), level)!;

        Assert.Equal([Stop.Lift, Stop.Scrap, Stop.Lift, Stop.WayOut, Stop.Ship], course.Legs.Select(l => l.To));
        Assert.Equal(OpenFloor.In(200), course.Legs[1].Walk.Corners[0]);
        Assert.Equal(OpenFloor.In(10), course.Legs[3].Walk.Corners[0]);
    }

    [Fact]
    public void InTheAirWhereNoWayLeads_TheCourseStands()
    {
        var level = At([Main]);
        var ground = new OpenFloor();
        var guide = new Guide.Thinking.Guide(ground, Pace);
        Thing[] things = [Scrap(1, 20, OpenFloor.In(30))];
        var before = guide.Update(Inside(OpenFloor.In(0), things), level);

        ground.InTheAir = OpenFloor.In(5);
        var during = guide.Update(Inside(OpenFloor.In(5), things), level);

        Assert.Same(before, during);
    }

    [Fact]
    public void OnTheOtherSideOfADoorWithNoWayYet_TheOldLineIsGone()
    {
        var level = At([Main]);
        var ground = new OpenFloor();
        var guide = new Guide.Thinking.Guide(ground, Pace);
        guide.Update(Inside(OpenFloor.In(0), []), level);

        ground.InTheAir = Main.Outside;
        var course = guide.Update(new Scene { Me = Main.Outside, Hands = 4, FreeHands = 4, SecondsLeft = 400 }, level);

        Assert.Null(course);
    }

    [Fact]
    public void AnUnlockedDoor_OpensTheWayToWhatLiesBehindIt()
    {
        var ground = new OpenFloor { WallAt = 50 };
        var guide = new Guide.Thinking.Guide(ground, Pace);
        Thing[] things = [Scrap(1, 90, OpenFloor.In(60))];
        Assert.Empty(guide.Update(Inside(OpenFloor.In(0), things), At([Main]))!.Errand.Things);

        ground.WallAt = null;
        var course = guide.Update(Inside(OpenFloor.In(0), things), At([Main]))!;

        Assert.Single(course.Errand.Things);
    }

    [Fact]
    public void TheWayHome_IsByTheNearestExit()
    {
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);

        var course = guide.Update(Inside(OpenFloor.In(0), [Scrap(1, 90, OpenFloor.In(90))]), At([Main, Fire]))!;

        Assert.Same(Fire, course.Legs[1].Door);
    }

    [Fact]
    public void AMineOnTheWay_IsWalkedAround()
    {
        Danger[] mine = [new("mine", OpenFloor.In(10), 1.9f, 10)];
        var level = new Level(Vector3.Zero, [Main], null, mine, [OpenFloor.In(10, 4), OpenFloor.In(10, 30)]);
        var ways = new Ways(new OpenFloor(), level);

        var walk = Assert.Single(ways.Find(OpenFloor.In(0), OpenFloor.In(20), false)!);

        Assert.Equal(0, walk.Exposure);
        Assert.Contains(OpenFloor.In(10, 4), walk.Corners);
    }

    [Fact]
    public void AMineWithNoWayAround_IsNotTurnedBackFrom()
    {
        Danger[] mine = [new("mine", OpenFloor.In(10), 1.9f, 10)];
        var ways = new Ways(new OpenFloor(), new Level(Vector3.Zero, [Main], null, mine, []));

        var walk = Assert.Single(ways.Find(OpenFloor.In(0), OpenFloor.In(20), false)!);

        Assert.Equal(38, walk.Exposure, 2);
    }

    [Fact]
    public void MeasuringABigFacility_StopsWhenTheFrameIsOverAndGoesOnInTheNext()
    {
        var maze = RecordedMaze.Load("offense-17775179");
        var follower = new Follower(maze, maze.Level, maze.Things, Pace, 450);
        var left = 100;

        Assert.False(follower.Guide.Measure(follower.Scene(), maze.Level, () => left-- > 0));
        Assert.Equal(100, maze.Asked);
        Assert.True(follower.Guide.Measure(follower.Scene(), maze.Level, () => true));

        var asked = maze.Asked;
        Assert.True(follower.Guide.Measure(follower.Scene(), maze.Level, () => false));
        Assert.Equal(asked, maze.Asked);
    }

    [Fact]
    public void ToolsInHand_LeaveFewerForScrap()
    {
        var guide = new Guide.Thinking.Guide(new OpenFloor(), Pace);
        Thing[] things = [Scrap(1, 90, OpenFloor.In(5)), Scrap(2, 80, OpenFloor.In(6)), Scrap(3, 70, OpenFloor.In(7))];
        // Enough time for one trip only.
        Scene With(int hands) => new() { Me = Vector3.Zero, Aboard = true, Things = things, Hands = hands, FreeHands = hands, SecondsLeft = 60 };

        Assert.Equal([1, 2], guide.Update(With(2), At([Main]))!.Errand.Things.Select(t => t.Id).Order());
        Assert.Equal(3, guide.Update(With(3), At([Main]))!.Errand.Things.Count);
    }

    [Fact]
    public void FollowingThePlayer_IsQuickEnoughForEveryLook()
    {
        var maze = RecordedMaze.Load("offense-17775179");
        var follower = new Follower(maze, maze.Level, maze.Things, Pace, 450);
        follower.Guide.Update(follower.Scene(), maze.Level);
        var watch = Stopwatch.StartNew();

        for (var i = 0; i < 100; i++)
        {
            follower.Guide.Update(follower.Scene(), maze.Level);
        }

        Assert.True(watch.ElapsedMilliseconds < 2000, $"{watch.ElapsedMilliseconds} ms for 100 looks");
    }

    private static Level At(DoorPair[] doors, Lift? lift = null)
    {
        return new Level(Vector3.Zero, doors, lift, [], []);
    }

    private static Thing Scrap(int id, int value, Vector3 at)
    {
        return new Thing(id, at, new Piece($"piece {id}", value, 0, false));
    }

    private static Scene Inside(Vector3 at, Thing[] things, float seconds = 400)
    {
        return new Scene { Me = at, Inside = true, Things = things, Hands = 4, FreeHands = 4, SecondsLeft = seconds };
    }
}
