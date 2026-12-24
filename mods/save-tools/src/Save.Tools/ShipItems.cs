using Live.Protocol;
using Newtonsoft.Json.Linq;

namespace Save.Tools;

public sealed record ShipItem(int Id, JToken Place, int? Value, int? Detail);

/// <summary>
/// The items lying in the ship. The save has them as four lists: kinds and places, one entry each per item;
/// values, for scrap only; and saved numbers, only for the kinds that have one. The game reads the
/// last two in step with the kinds, so all four have to agree.
/// </summary>
public static class ShipItems
{
    public const string KindsKey = "shipGrabbableItemIDs";
    public const string PlacesKey = "shipGrabbableItemPos";
    public const string ValuesKey = "shipScrapValues";
    public const string DetailsKey = "shipItemSaveData";

    /// <summary>The game stops saving items after this many.</summary>
    public const int Most = 400;

    public static readonly string[] Keys = [KindsKey, PlacesKey, ValuesKey, DetailsKey];

    public static List<ShipItem> Read(SaveDocument save)
    {
        var kinds = save.Ints(KindsKey);
        var places = save.Places(PlacesKey);
        var values = new Queue<int>(save.Ints(ValuesKey));
        var details = new Queue<int>(save.Ints(DetailsKey));
        var unknown = kinds
            .Where(k => GameLists.Item(k) == null)
            .Distinct()
            .ToList();
        if (unknown.Count > 0)
        {
            throw new ToolException($"The ship holds items the game's own list doesn't have (number {string.Join(", ", unknown)}), likely a mod's: which values belong to which item can't be told");
        }
        var known = kinds.Select(k => GameLists.Item(k)!).ToList();
        if (places.Count != kinds.Count
            || values.Count != known.Count(k => k.Scrap)
            || details.Count != known.Count(k => k.Detail != Detail.None))
        {
            throw new ToolException($"The save's lists of items don't agree: {kinds.Count} items, {places.Count} places, {values.Count} scrap values, {details.Count} saved numbers");
        }
        return known
            .Select((kind, i) => new ShipItem(
                kind.Id,
                places[i],
                kind.Scrap ? values.Dequeue() : null,
                kind.Detail != Detail.None ? details.Dequeue() : null))
            .ToList();
    }

    public static void Write(SaveDocument save, IReadOnlyList<ShipItem> items)
    {
        SetOrRemove(save, KindsKey, SaveDocument.WholeList, items.Select(i => i.Id).ToList());
        SetOrRemove(save, PlacesKey, SaveDocument.PlaceList, items.Select(i => i.Place).ToList());
        SetOrRemove(save, ValuesKey, SaveDocument.WholeList, items.Where(i => i.Value != null).Select(i => i.Value!.Value).ToList());
        SetOrRemove(save, DetailsKey, SaveDocument.WholeList, items.Where(i => i.Detail != null).Select(i => i.Detail!.Value).ToList());
    }

    /// <summary>An item in words: its name, its value, and what its saved number says.</summary>
    public static string Describe(ShipItem item)
    {
        var kind = GameLists.Item(item.Id)!;
        var detail = kind.Detail switch
        {
            Detail.Shells => $"{item.Detail} shells",
            Detail.Fill => $"{item.Detail}% full",
            Detail.Contents => $"holds {GameLists.ItemName(item.Detail!.Value)}",
            _ => null,
        };
        string?[] parts = [item.Value == null ? null : $"worth {item.Value}", detail];
        var about = string.Join(", ", parts.Where(p => p != null));
        return about.Length == 0 ? kind.Name : $"{kind.Name} ({about})";
    }

    /// <summary>A list the game would have nothing to write in is a key the game takes out.</summary>
    private static void SetOrRemove<T>(SaveDocument save, string key, string type, List<T> list)
    {
        if (list.Count == 0)
        {
            save.Remove(key);
            return;
        }
        save.Set(key, type, list);
    }
}
