using System.Globalization;
using Live.Protocol;
using Newtonsoft.Json.Linq;

namespace Save.Tools;

/// <summary>Changes, takes out and adds items in the ship, in that order. Numbers are those of the save as it was.</summary>
internal static class ItemEdits
{
    // The box the game checks saved places against (shipBounds). It moves an item from outside it to a spot by the door.
    private static readonly (double Low, double High) InX = (-9.11, 14.64);
    private static readonly (double Low, double High) InY = (-0.61, 9.50);
    private static readonly (double Low, double High) InZ = (-20.08, -7.63);

    // That same spot, which is free floor. New items lie side by side along it.
    private const double FreeX = 3.17;
    private const double FreeY = 0.84;
    private const double FreeZ = -12.22;
    private const double Apart = 0.2;
    private const int InARow = 8;

    /// <summary>With a ship full of items worth this much, the game's sums still fit its numbers.</summary>
    private const int MostValue = 1000000;

    public static void Apply(SaveDocument save, JObject[] set, int[] remove, JObject[] add, List<string> done)
    {
        var items = ShipItems.Read(save);
        var before = items.Count;
        var seen = new HashSet<int>();
        foreach (var asked in set)
        {
            Known(asked, "setItems", "number", "value", "detail");
            var number = Number(asked, "number", before) ?? throw new ToolException("setItems needs the number of an item");
            Once(seen, number);
            var old = items[number];
            var kind = GameLists.Item(old.Id)!;
            if (!Given(asked, "value") && !Given(asked, "detail"))
            {
                throw new ToolException($"setItems says nothing to change about item {number}");
            }
            items[number] = old with
            {
                Value = Given(asked, "value") ? Value(kind, asked) : old.Value,
                Detail = Given(asked, "detail") ? DetailOf(kind, asked) : old.Detail,
            };
            done.Add($"item {number}: {ShipItems.Describe(old)} -> {ShipItems.Describe(items[number])}");
        }
        foreach (var number in remove)
        {
            InRange(number, before);
            Once(seen, number);
            done.Add($"item {number} taken out: {ShipItems.Describe(items[number])}");
        }
        foreach (var number in remove.OrderDescending())
        {
            items.RemoveAt(number);
        }
        for (var i = 0; i < add.Length; i++)
        {
            Known(add[i], "addItems", "item", "value", "detail", "place");
            var name = add[i]["item"]?.Type == JTokenType.String ? (string)add[i]["item"]! : throw new ToolException("addItems needs the name of an item");
            var kind = GameLists.FindItem(name);
            if (kind.Scrap && !Given(add[i], "value"))
            {
                throw new ToolException($"{kind.Name} is scrap, so it needs a value");
            }
            var item = new ShipItem(kind.Id, Place(add[i], i), Value(kind, add[i]), DetailOf(kind, add[i]));
            items.Add(item);
            done.Add($"added: {ShipItems.Describe(item)}");
        }
        if (add.Length > 0 && items.Count > ShipItems.Most)
        {
            throw new ToolException($"That makes {items.Count} items; the game saves only the first {ShipItems.Most} in the ship, so the rest would be lost");
        }
        ShipItems.Write(save, items);
    }

    private static int? Value(ItemKind kind, JObject asked)
    {
        if (!Given(asked, "value"))
        {
            return null;
        }
        if (!kind.Scrap)
        {
            throw new ToolException($"{kind.Name} is not scrap: a save has no value for it");
        }
        return Number(asked, "value", MostValue + 1);
    }

    private static int? DetailOf(ItemKind kind, JObject asked)
    {
        var given = Given(asked, "detail");
        switch (kind.Detail)
        {
            case Detail.Shells:
                return given ? Number(asked, "detail", 3) : 2;
            case Detail.Fill:
                return given ? Number(asked, "detail", 101) : 100;
            case Detail.Contents:
                return asked["detail"]?.Type == JTokenType.String
                    ? GameLists.FindItem((string)asked["detail"]!).Id
                    : throw new ToolException($"{kind.Name} needs a detail: the name of the item in it");
            default:
                if (given)
                {
                    throw new ToolException($"{kind.Name} has no detail that can be set");
                }
                return kind.Detail switch
                {
                    Detail.BoosterName => -1,
                    Detail.Unused => 0,
                    _ => null,
                };
        }
    }

    private static JToken Place(JObject asked, int order)
    {
        if (!Given(asked, "place"))
        {
            return PlaceAt(FreeX + Apart * (order % InARow), FreeY, FreeZ + Apart * (order / InARow % InARow));
        }
        var numbers = asked["place"] is JArray list && list.Count == 3 && list.All(n => n.Type is JTokenType.Integer or JTokenType.Float)
            ? list.Select(n => (double)n).ToList()
            : throw new ToolException("A place is three numbers: [x, y, z]");
        var inside = Within(numbers[0], InX) && Within(numbers[1], InY) && Within(numbers[2], InZ);
        if (!inside)
        {
            throw new ToolException($"That place is outside the ship, and the game would move the item to the door. x is {Range(InX)}, y {Range(InY)}, z {Range(InZ)}");
        }
        return PlaceAt(numbers[0], numbers[1], numbers[2]);
    }

    private static JObject PlaceAt(double x, double y, double z)
    {
        return new JObject { ["x"] = (float)x, ["y"] = (float)y, ["z"] = (float)z };
    }

    private static bool Within(double number, (double Low, double High) range)
    {
        return number >= range.Low && number <= range.High;
    }

    private static string Range((double Low, double High) range)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{range.Low} to {range.High}");
    }

    private static bool Given(JObject asked, string name)
    {
        return asked[name] != null && asked[name]!.Type != JTokenType.Null;
    }

    /// <summary>A whole number from 0, below the limit.</summary>
    private static int? Number(JObject asked, string name, int limit)
    {
        if (!Given(asked, name))
        {
            return null;
        }
        var most = limit - 1;
        if (asked[name] is JValue { Value: long or int } value && (long)value is var number && number >= 0 && number <= most)
        {
            return (int)number;
        }
        throw new ToolException($"{name} must be a whole number from 0 to {most}, not {asked[name]!.ToString(Newtonsoft.Json.Formatting.None)}");
    }

    private static void InRange(int number, int count)
    {
        if (number < 0 || number >= count)
        {
            throw new ToolException($"There is no item {number}: the ship has {count}, numbered from 0");
        }
    }

    private static void Once(HashSet<int> seen, int number)
    {
        if (!seen.Add(number))
        {
            throw new ToolException($"Item {number} is named twice");
        }
    }

    private static void Known(JObject asked, string argument, params string[] names)
    {
        var unknown = asked.Properties()
            .Select(p => p.Name)
            .Except(names)
            .ToList();
        if (unknown.Count > 0)
        {
            throw new ToolException($"{argument} has no {string.Join(", ", unknown)}; each entry takes: {string.Join(", ", names)}");
        }
    }
}
