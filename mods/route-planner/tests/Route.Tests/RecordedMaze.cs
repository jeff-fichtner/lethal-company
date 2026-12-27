using System.Numerics;
using System.Text.Json;
using Live.Tools.Thinking;
using Route.Guide.Thinking;
using Route.Planner.Thinking;

namespace Route.Tests;

/// <summary>
/// A facility as live control wrote it down in the running game: where its rooms, scrap, traps and entrances are.
/// The walkable map itself was not written down, so ways here lead from room to neighbouring room.
/// </summary>
internal sealed class RecordedMaze : IGround
{
    private const float Underground = -80;
    private const float Neighbours = 16;
    private const float Storey = 7;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // The game's own weights and hands for the kinds of scrap in the files; the others weigh little.
    private static readonly Dictionary<string, (float weight, bool bothHands)> Heavy = new()
    {
        ["V-type engine"] = (0.15f, true),
        ["Large axle"] = (0.15f, true),
        ["Metal sheet"] = (0.25f, false),
        ["Bottles"] = (0.18f, true),
        ["Big bolt"] = (0.19f, false),
        ["Apparatus"] = (0.3f, true),
    };

    private readonly Vector3[] _rooms;
    private readonly List<(int to, float metres)>[] _next;
    private readonly List<(int a, int b)> _passages = [];

    private RecordedMaze(Record record)
    {
        _rooms = [.. record.Rooms.Select(At)];
        _next = [.. _rooms.Select(_ => new List<(int, float)>())];
        Join();
        Level = new Level(
            At(record.Ship),
            [.. record.Doors.Select(d => new DoorPair(d.Number, At(d.Outside), At(d.Inside)))],
            null,
            [.. record.Traps.Select(t => t.Kind == "mine" ? new Danger("mine", At(t.At), 1.9f, 10) : new Danger(t.Kind, At(t.At), 9, 8))],
            _rooms);
        Things = [.. record.Scrap.Where(s => s.Name != "Apparatus").Select((s, i) => new Thing(i + 1, At(s.At), Seen(s)))];
    }

    public static string[] Names { get; } = ["experimentation-1001", "experimentation-4004", "experimentation-73310272", "offense-17775179"];

    public Level Level { get; }

    public IReadOnlyList<Thing> Things { get; }

    public int Asked { get; private set; }

    public static RecordedMaze Load(string name)
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Mazes", $"{name}.json");
        return new RecordedMaze(JsonSerializer.Deserialize<Record>(File.ReadAllText(file), Web)!);
    }

    public IReadOnlyList<Vector3>? Way(Vector3 from, Vector3 to, bool bothHands)
    {
        Asked++;
        if (from.Y > Underground != to.Y > Underground)
        {
            return null;
        }
        if (from.Y > Underground || Vector3.Distance(from, to) < 6)
        {
            return [from, to];
        }
        // A place joins the map on the passage nearest to it, from where both its ends are reached.
        var start = Passage(from);
        var goal = Passage(to);
        if (start == goal)
        {
            return [from, to];
        }
        var before = Enumerable.Repeat(-1, _rooms.Length).ToArray();
        var far = Enumerable.Repeat(float.PositiveInfinity, _rooms.Length).ToArray();
        var open = new PriorityQueue<int, float>();
        foreach (var room in new[] { start.a, start.b })
        {
            far[room] = Vector3.Distance(from, _rooms[room]);
            open.Enqueue(room, far[room]);
        }
        while (open.TryDequeue(out var room, out var metres))
        {
            if (metres > far[room])
            {
                continue;
            }
            foreach (var (next, step) in _next[room])
            {
                if (metres + step < far[next])
                {
                    far[next] = metres + step;
                    before[next] = room;
                    open.Enqueue(next, far[next]);
                }
            }
        }
        var way = new List<Vector3> { to };
        for (var room = far[goal.a] + Vector3.Distance(_rooms[goal.a], to) < far[goal.b] + Vector3.Distance(_rooms[goal.b], to) ? goal.a : goal.b; room >= 0; room = before[room])
        {
            way.Insert(0, _rooms[room]);
        }
        way.Insert(0, from);
        return way;
    }

    private static Piece Seen(Scrap scrap)
    {
        var (weight, bothHands) = Heavy.GetValueOrDefault(scrap.Name, (0.05f, false));
        return new Piece(scrap.Name, scrap.Value, weight, bothHands);
    }

    private static Vector3 At(float[] place)
    {
        return new Vector3(place[0], place[1], place[2]);
    }

    private (int a, int b) Passage(Vector3 place)
    {
        return _passages.MinBy(p =>
        {
            var along = _rooms[p.b] - _rooms[p.a];
            var part = Math.Clamp(Vector3.Dot(place - _rooms[p.a], along) / Math.Max(1e-3f, along.LengthSquared()), 0, 1);
            return Vector3.Distance(place, _rooms[p.a] + (along * part));
        });
    }

    /// <summary>Joins neighbouring rooms, and then the parts still apart at their nearest rooms, as no part of a facility is cut off.</summary>
    private void Join()
    {
        var part = Enumerable.Range(0, _rooms.Length).ToArray();
        var pairs = (from a in Enumerable.Range(0, _rooms.Length)
                     from b in Enumerable.Range(0, a)
                     let metres = Vector3.Distance(_rooms[a], _rooms[b])
                     orderby metres
                     select (a, b, metres)).ToList();
        foreach (var (a, b, metres) in pairs)
        {
            var near = metres < Neighbours && MathF.Abs(_rooms[a].Y - _rooms[b].Y) < Storey;
            if (!near && part[a] == part[b])
            {
                continue;
            }
            _passages.Add((a, b));
            _next[a].Add((b, metres));
            _next[b].Add((a, metres));
            var (from, to) = (part[a], part[b]);
            for (var i = 0; i < part.Length; i++)
            {
                part[i] = part[i] == from ? to : part[i];
            }
        }
    }

    private sealed record Record(float[] Ship, Door[] Doors, float[][] Rooms, Scrap[] Scrap, Trap[] Traps);

    private sealed record Door(int Number, float[] Outside, float[] Inside);

    private sealed record Scrap(string Name, int Value, float[] At);

    private sealed record Trap(string Kind, float[] At);
}
