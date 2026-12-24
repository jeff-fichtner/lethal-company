using Live.Protocol;

namespace Save.Tools;

/// <summary>Furniture, ship upgrades and suits, bought or taken back.</summary>
internal static class FurnitureEdits
{
    public const string BoughtKey = "UnlockedShipObjects";
    public const string LuckyKey = "LuckyFurniture";
    public const string StoredKey = "ShipUnlockStored_";

    private static readonly string[] PlacedKeys = ["ShipUnlockMoved_", "ShipUnlockPos_", "ShipUnlockRot_"];

    public static IEnumerable<string> KeysOf(IEnumerable<string> names)
    {
        var own = names
            .Select(n => GameLists.FindFurnishing(n).Name)
            .SelectMany(n => PlacedKeys.Append(StoredKey).Select(k => k + n));
        return own.Append(BoughtKey).Append(LuckyKey);
    }

    public static void Apply(SaveDocument save, string[] buy, string[] takeBack, List<string> done)
    {
        // The game places each entry of the list as it reads it; one that is there twice stops it halfway.
        var bought = save.Ints(BoughtKey);
        foreach (var name in buy)
        {
            var piece = Changeable(name);
            if (bought.Contains(piece.Id))
            {
                throw new ToolException($"The ship already has {piece.Name}");
            }
            bought.Add(piece.Id);
            OutOfStorage(save, piece);
            done.Add($"bought: {piece.Name}");
        }
        var lucky = save.Ints(LuckyKey);
        foreach (var name in takeBack)
        {
            var piece = Changeable(name);
            if (buy.Any(b => GameLists.FindFurnishing(b).Id == piece.Id))
            {
                throw new ToolException($"{piece.Name} is both bought and taken back");
            }
            if (!bought.Remove(piece.Id))
            {
                throw new ToolException($"The ship doesn't have {piece.Name}");
            }
            lucky.RemoveAll(id => id == piece.Id);
            OutOfStorage(save, piece);
            foreach (var key in PlacedKeys)
            {
                save.Remove(key + piece.Name);
            }
            done.Add($"taken back: {piece.Name}");
        }
        Write(save, BoughtKey, bought.Order().ToList());
        if (lucky.Count != save.Ints(LuckyKey).Count)
        {
            Write(save, LuckyKey, lucky);
        }
    }

    private static Furnishing Changeable(string name)
    {
        var piece = GameLists.FindFurnishing(name);
        return piece.ComesWithTheShip
            ? throw new ToolException($"{piece.Name} comes with the ship: the game puts it there whatever the save says")
            : piece;
    }

    private static void OutOfStorage(SaveDocument save, Furnishing piece)
    {
        if (save.Bool(StoredKey + piece.Name) == true)
        {
            save.Set(StoredKey + piece.Name, SaveDocument.YesNo, false);
        }
    }

    private static void Write(SaveDocument save, string key, List<int> ids)
    {
        if (ids.Count == 0)
        {
            save.Remove(key);
            return;
        }
        save.Set(key, SaveDocument.WholeList, ids);
    }
}
