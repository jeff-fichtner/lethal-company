using System.Linq;
using System.Numerics;
using Live.Tools.Thinking;
using Xunit;

namespace Live.Tests;

public class RecordingTests
{
    private float _time;

    [Fact]
    public void EachWayBetweenTheShipAndADoorIsALeg()
    {
        var recording = new Recording();
        Go(recording, "ship", 0);
        Go(recording, "outside", 1);
        Go(recording, "outside", 2);
        Go(recording, "inside", 100, door: "entrance 0");
        Go(recording, "inside", 101);
        Go(recording, "outside", 50, door: "entrance 1");
        Go(recording, "ship", 0);

        Assert.Equal(
            new[] { "outside: ship to entrance 0", "inside: entrance 0 to entrance 1", "outside: entrance 1 to ship" },
            recording.Legs.Select(l => $"{l.Area}: {l.From} to {l.To}"));
    }

    [Fact]
    public void TellsWhenALegEnded()
    {
        var recording = new Recording();

        Assert.False(Go(recording, "ship", 0));
        Assert.False(Go(recording, "outside", 1));
        Assert.True(Go(recording, "inside", 100));
        Assert.True(recording.End("died"));
        Assert.False(recording.End("died"));
        Assert.Equal("died", recording.Legs.Last().To);
    }

    [Fact]
    public void StandingStillAddsNothing()
    {
        var recording = new Recording();
        Go(recording, "outside", 0);
        Go(recording, "outside", 0.1f);
        Go(recording, "outside", 0.2f);
        Go(recording, "outside", 0.5f);

        Assert.Equal(new[] { 0f, 0.5f }, recording.Legs.Single().Moments.Select(m => m.At.X));
    }

    [Fact]
    public void TakeOffAndLandingAreKeptExactly()
    {
        var recording = new Recording();
        Go(recording, "outside", 0);
        Go(recording, "outside", 0.1f, Gait.Jump);
        Go(recording, "outside", 0.2f, Gait.Jump);
        Go(recording, "outside", 0.3f);

        Assert.Equal(new[] { 0f, 0.1f, 0.3f }, recording.Legs.Single().Moments.Select(m => m.At.X));
    }

    private bool Go(Recording recording, string area, float x, Gait gait = Gait.Walk, string door = "entrance 0")
    {
        _time += 0.1f;
        return recording.Add(new Moment(_time, area, new Vector3(x, 0, 0), gait), () => door);
    }
}
