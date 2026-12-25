using System.Numerics;
using Route.Guide.Thinking;
using Route.Planner.Thinking;

namespace Route.Tests;

public class WordsTests
{
    private static readonly DoorPair Main = new(0, new Vector3(0, 0, 70), OpenFloor.In(0));
    private static readonly DoorPair Fire = new(1, new Vector3(0, 0, 70), OpenFloor.In(30));
    private static readonly Level Level = new(Vector3.Zero, [Main, Fire], null, [], []);
    private static readonly Pace Pace = new() { MetresPerSecond = 1, SecondsPerPiece = 0, SecondsPerDoor = 0, SecondsAtShip = 0 };

    [Fact]
    public void Inside_TheyNameTheNextPieceWhatFollowsAndTheTimeToSpare()
    {
        var things = new[] { Flask(OpenFloor.In(10)), Bolt(OpenFloor.In(20)) };

        var words = Say(new Scene { Me = OpenFloor.In(0), Inside = true, Things = things, Hands = 4, FreeHands = 4, SecondsLeft = 200 }, 85);

        Assert.Equal("Get the Flask (21), 10 m", words.Now);
        Assert.Equal("Then: Big bolt (30), out by fire exit 1, the ship", words.Next);
        Assert.Equal("The quota lacks 85. Aboard 1:40 before 18:30", words.Why);
    }

    [Fact]
    public void Outside_TheyNameTheEntrance()
    {
        var words = Say(new Scene { Me = Vector3.Zero, Aboard = true, Things = [Flask(OpenFloor.In(10))], Hands = 4, FreeHands = 4, SecondsLeft = 200 }, 0);

        Assert.Equal("Go in by the main entrance, 70 m", words.Now);
        Assert.StartsWith("The quota is covered.", words.Why);
    }

    [Fact]
    public void TooLateToBeBackInTime_TheySayHurry()
    {
        var words = Say(new Scene { Me = OpenFloor.In(1), Inside = true, Hands = 4, FreeHands = 4, SecondsLeft = 5 }, 0);

        Assert.Equal("Go out by the main entrance, 1 m", words.Now);
        Assert.EndsWith("Aboard 1:06 after 18:30: hurry", words.Why);
    }

    [Theory]
    [InlineData(400, "Then: set out again")]
    [InlineData(100, "Then: stay aboard")]
    public void OnTheWayToTheShipWithALoad_TheySayWhetherAnotherTripFits(float seconds, string next)
    {
        var words = Say(new Scene { Me = new Vector3(0, 0, 60), Carrying = true, Things = [Flask(OpenFloor.In(10))], Hands = 4, FreeHands = 3, SecondsLeft = seconds }, 0);

        Assert.Equal("Go back to the ship, 60 m", words.Now);
        Assert.Equal(next, words.Next);
    }

    [Fact]
    public void AboardWithTooLittleTimeLeft_TheySayToStay()
    {
        var words = Say(new Scene { Me = Vector3.Zero, Aboard = true, Things = [Flask(OpenFloor.In(10))], Hands = 4, FreeHands = 4, SecondsLeft = 5 }, 10);

        Assert.Equal("Stay aboard: the day is done", words.Now);
        Assert.Equal("Nothing more fits before 18:30", words.Next);
    }

    [Theory]
    [InlineData(6f, 0f, 0f)]
    [InlineData(24f, 0f, 1080f)]
    [InlineData(18.5f, 0.5f, 210f)]
    public void TheClock_CountsTheSecondsUntilAnHour(float hour, float dayPart, float seconds)
    {
        Assert.Equal(seconds, DayClock.SecondsUntil(hour, dayPart, hoursInDay: 18, secondsInDay: 1080, speed: 1), 2);
        Assert.Equal("18:30", DayClock.Told(18.5f));
    }

    private static Words Say(Scene scene, int toQuota)
    {
        var course = new Guide.Thinking.Guide(new OpenFloor(), Pace).Update(scene, Level)!;
        return Words.For(course, scene, "18:30", toQuota);
    }

    private static Thing Flask(Vector3 at)
    {
        return new Thing(1, at, new Piece("Flask", 21, 0, false));
    }

    private static Thing Bolt(Vector3 at)
    {
        return new Thing(2, at, new Piece("Big bolt", 30, 0, false));
    }
}
