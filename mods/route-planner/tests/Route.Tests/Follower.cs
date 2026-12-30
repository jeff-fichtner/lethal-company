using System.Numerics;
using Route.Guide.Thinking;
using Route.Planner.Thinking;

namespace Route.Tests;

/// <summary>A player who does what the guide shows and nothing else, through a whole day.</summary>
internal sealed class Follower
{
    private const float Tick = 0.25f;

    private readonly IGround _ground;
    private readonly Level _level;
    private readonly List<Thing> _lying;
    private readonly List<Thing> _hands = [];
    private readonly Pace _pace;
    private float _busy;

    public Follower(IGround ground, Level level, IEnumerable<Thing> things, Pace pace, float seconds)
    {
        _ground = ground;
        _level = level;
        _lying = [.. things];
        _pace = pace;
        SecondsLeft = seconds;
        At = level.Ship;
        Aboard = true;
        Guide = new Guide.Thinking.Guide(ground, pace);
    }

    public Guide.Thinking.Guide Guide { get; }

    public Vector3 At { get; private set; }

    public bool Inside { get; private set; }

    public bool Aboard { get; private set; }

    public float SecondsLeft { get; private set; }

    public int Brought { get; private set; }

    public int FirstPlan { get; private set; }

    /// <summary>What happened: a piece taken, a door gone through, the ship reached or left.</summary>
    public int Events { get; private set; }

    public IReadOnlyList<Thing> Hands => _hands;

    public Scene Scene()
    {
        return new Scene
        {
            Me = At,
            Inside = Inside,
            Aboard = Aboard,
            Things = _lying,
            Hands = 4,
            FreeHands = 4 - _hands.Count,
            Carrying = _hands.Count > 0,
            HoldsBothHands = _hands.Any(t => t.Piece.BothHands),
            Weight = _hands.Sum(t => t.Piece.Weight),
            SecondsLeft = SecondsLeft,
        };
    }

    /// <summary>Follows until the guide says to stay aboard.</summary>
    public void FollowTheDay()
    {
        for (var tick = 0; tick < 20000; tick++)
        {
            SecondsLeft -= Tick;
            if (_busy > 0)
            {
                _busy -= Tick;
                continue;
            }
            var course = Guide.Update(Scene(), _level) ?? throw new InvalidOperationException($"No course from {At}");
            FirstPlan = tick == 0 ? course.Errand.Value : FirstPlan;
            if (course.Legs.Count == 0)
            {
                return;
            }
            Step(course.Legs[0]);
        }
        throw new InvalidOperationException("The day has no end");
    }

    private void Step(Leg leg)
    {
        var metres = _pace.MetresPerSecond * Tick / (1 + _hands.Sum(t => t.Piece.Weight));
        var rest = Ribbon.Ahead(leg.Walk.Corners, metres);
        if (Aboard && leg.To != Stop.Ship)
        {
            Aboard = false;
            Events++;
        }
        if (rest.Count > 0)
        {
            At = rest[0];
            return;
        }
        Events++;
        switch (leg.To)
        {
            case Stop.Scrap:
                if (_hands.Count == 4 || _hands.Any(t => t.Piece.BothHands))
                {
                    throw new InvalidOperationException($"No hand is free for the {leg.Thing!.Piece.Name}");
                }
                At = leg.Thing!.At;
                _lying.Remove(leg.Thing);
                _hands.Add(leg.Thing);
                _busy = _pace.SecondsPerPiece;
                break;
            case Stop.WayIn:
                At = leg.Door!.Inside;
                Inside = true;
                _busy = _pace.SecondsPerDoor;
                break;
            case Stop.WayOut:
                At = leg.Door!.Outside;
                Inside = false;
                _busy = _pace.SecondsPerDoor;
                break;
            case Stop.Ship:
                At = _level.Ship;
                Aboard = true;
                if (SecondsLeft >= 0)
                {
                    Brought += _hands.Sum(t => t.Piece.Value);
                }
                _hands.Clear();
                _busy = _pace.SecondsAtShip;
                break;
            case Stop.Lift:
                At = Vector3.Distance(At, _level.Lift!.Top) < Vector3.Distance(At, _level.Lift.Bottom) ? _level.Lift.Bottom : _level.Lift.Top;
                _busy = Ways.LiftRide / _pace.MetresPerSecond;
                break;
        }
    }
}
