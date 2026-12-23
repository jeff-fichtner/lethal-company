using Live.Protocol;
using Newtonsoft.Json.Linq;

namespace Save.Tools;

/// <summary>What to change in a ship's save; what is null or empty stays as it is.</summary>
public sealed record ShipEdit
{
    public int? Credits { get; init; }

    public int? Quota { get; init; }

    public int? Filled { get; init; }

    public int? Days { get; init; }

    public string? Moon { get; init; }

    public int? Seed { get; init; }

    public JObject[] SetItems { get; init; } = [];

    public int[] RemoveItems { get; init; } = [];

    public JObject[] AddItems { get; init; } = [];

    public string[] Buy { get; init; } = [];

    public string[] TakeBack { get; init; } = [];

    private const string CreditsKey = "GroupCredits";
    private const string RefundKey = "Reimburse";
    private const string QuotaKey = "ProfitQuota";
    private const string FilledKey = "QuotaFulfilled";
    private const string DeadlineKey = "DeadlineTime";
    private const string MoonKey = "CurrentPlanetID";
    private const string SeedKey = "RandomSeed";

    /// <summary>The game cuts credits to this at the next purchase.</summary>
    private const int MostCredits = 10000000;

    /// <summary>The game's own limit for a quota. The game adds each sale to what is filled, and this leaves room for that.</summary>
    private const int MostQuota = 1000000000;

    /// <summary>The seeds the game itself draws are below this.</summary>
    private const int SeedLimit = 100000000;

    /// <summary>
    /// The time left the game has with so many whole days to go. A day is 1080 long, and a day on a moon takes
    /// 1054 off, so a little is left on the last day: at nothing left, the deadline has passed.
    /// </summary>
    private static readonly int[] TimeLeft = [78, 1132, 2186, 3240];

    private bool ChangesItems => SetItems.Length + RemoveItems.Length + AddItems.Length > 0;

    private bool ChangesFurniture => Buy.Length + TakeBack.Length > 0;

    /// <summary>Whether it names things by their number in the game's lists.</summary>
    public bool UsesLists => Moon != null || ChangesItems || ChangesFurniture;

    /// <summary>The save with the edit made, and what was done in words. The save given stays as it is.</summary>
    public (SaveDocument Edited, List<string> Done) Apply(SaveDocument save)
    {
        if (SetItems.Contains(null!) || AddItems.Contains(null!) || Buy.Contains(null!) || TakeBack.Contains(null!))
        {
            throw new ToolException("A list has an empty entry in it");
        }
        var edited = save.Copy();
        var done = new List<string>();
        SetNumbers(edited, done);
        if (ChangesItems)
        {
            ItemEdits.Apply(edited, SetItems, RemoveItems, AddItems, done);
        }
        if (ChangesFurniture)
        {
            FurnitureEdits.Apply(edited, Buy, TakeBack, done);
        }
        return (edited, done);
    }

    /// <summary>The keys this edit may change; any other has to stay as it is.</summary>
    public HashSet<string> MayChange()
    {
        var keys = new HashSet<string>();
        AddWhen(Credits != null, CreditsKey, RefundKey);
        AddWhen(Quota != null, QuotaKey);
        AddWhen(Filled != null, FilledKey);
        AddWhen(Days != null, DeadlineKey);
        AddWhen(Moon != null, MoonKey);
        AddWhen(Seed != null, SeedKey);
        AddWhen(ChangesItems, ShipItems.Keys);
        if (ChangesFurniture)
        {
            keys.UnionWith(FurnitureEdits.KeysOf(Buy.Concat(TakeBack)));
        }
        return keys;

        void AddWhen(bool changes, params string[] names)
        {
            if (changes)
            {
                keys.UnionWith(names);
            }
        }
    }

    private void SetNumbers(SaveDocument save, List<string> done)
    {
        if (Credits != null)
        {
            SetWhole(save, CreditsKey, "credits", Credits.Value, MostCredits, done);
            // The game adds the refund to the credits as it loads them.
            if (save.Int(RefundKey) is int refund && refund != 0)
            {
                save.Set(RefundKey, SaveDocument.Whole, 0);
                done.Add($"refund: {refund} -> 0, which the game would add to the credits");
            }
        }
        if (Quota != null)
        {
            SetWhole(save, QuotaKey, "quota", Quota.Value, MostQuota, done);
        }
        if (Filled != null)
        {
            SetWhole(save, FilledKey, "filled", Filled.Value, MostQuota, done);
        }
        if (Days != null)
        {
            if (Days < 0 || Days >= TimeLeft.Length)
            {
                throw new ToolException($"days must be 0 to {TimeLeft.Length - 1}, not {Days}: with more than the game's own {TimeLeft.Length - 1} the Company's price falls below its lowest, and then below nothing");
            }
            var old = save.Int(DeadlineKey);
            save.Set(DeadlineKey, SaveDocument.Whole, TimeLeft[Days.Value]);
            done.Add($"time left: {Said(old)} -> {TimeLeft[Days.Value]} ({Days} whole days)");
        }
        if (Moon != null)
        {
            var moon = GameLists.FindMoon(Moon);
            var old = save.Int(MoonKey);
            save.Set(MoonKey, SaveDocument.Whole, moon.Id);
            done.Add($"moon: {(old == null ? Said(old) : GameLists.MoonName(old.Value))} -> {moon.Name}");
        }
        if (Seed != null)
        {
            SetWhole(save, SeedKey, "seed", Seed.Value, SeedLimit - 1, done);
            done.Add("The seed decides the weather and the shop's sales until the next landing. Landing draws a new one, so it doesn't choose the maze");
        }
    }

    private static void SetWhole(SaveDocument save, string key, string name, int value, int most, List<string> done)
    {
        if (value < 0 || value > most)
        {
            throw new ToolException($"{name} must be a whole number from 0 to {most}, not {value}");
        }
        var old = save.Int(key);
        save.Set(key, SaveDocument.Whole, value);
        done.Add($"{name}: {Said(old)} -> {value}");
    }

    private static string Said(int? old)
    {
        return old?.ToString() ?? "not in the save";
    }
}
