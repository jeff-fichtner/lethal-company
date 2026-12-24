using Live.Protocol;

namespace Save.Tools;

/// <summary>What a save holds, in the words the game uses.</summary>
internal static class SaveView
{
    private const int DayLength = 1080;

    public static object Of(SaveFile file, bool all)
    {
        var save = file.Document;
        if (all || file.Kind != SaveKind.Ship)
        {
            return new
            {
                save = file.Path,
                kind = file.Kind,
                values = save.Keys.ToDictionary(k => k, k => save.Value(k)),
            };
        }
        return new
        {
            save = file.Path,
            kind = file.Kind,
            startedInVersion = save.Int("FileGameVers"),
            credits = save.Int("GroupCredits"),
            refundAddedOnLoad = save.Int("Reimburse"),
            quota = save.Int("ProfitQuota"),
            filled = save.Int("QuotaFulfilled"),
            quotasMet = save.Int("QuotasPassed"),
            days = save.Int("DeadlineTime") / DayLength,
            timeLeft = save.Int("DeadlineTime"),
            moon = Named(save.Int("CurrentPlanetID"), GameLists.MoonName),
            seed = save.Int("RandomSeed"),
            daysPlayed = save.Int("Stats_DaysSpent"),
            deaths = save.Int("Stats_Deaths"),
            scrapCollected = save.Int("Stats_ValueCollected"),
            steps = save.Int("Stats_StepsTaken"),
            items = Items(save),
            furniture = Furniture(save),
            keys = save.Keys.Count(),
        };
    }

    private static object Items(SaveDocument save)
    {
        try
        {
            return ShipItems.Read(save)
                .Select((item, number) => new { number, item = ShipItems.Describe(item), place = item.Place })
                .ToList();
        }
        catch (ToolException e)
        {
            return e.Message;
        }
    }

    private static object Furniture(SaveDocument save)
    {
        return save.Ints(FurnitureEdits.BoughtKey)
            .Select(id =>
            {
                var name = GameLists.FurnishingName(id);
                return save.Bool(FurnitureEdits.StoredKey + name) == true ? $"{name} (in storage)" : name;
            })
            .ToList();
    }

    private static string? Named(int? id, Func<int, string> name)
    {
        return id == null ? null : name(id.Value);
    }
}
