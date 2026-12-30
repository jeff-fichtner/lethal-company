using Live.Protocol;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace Save.Tools;

/// <summary>The tools a session calls.</summary>
public static class ToolSet
{
    private static SaveShelf? _shelf;

    private static SaveShelf Shelf => _shelf ?? throw new InvalidOperationException("The tools have no folders yet");

    public static McpEndpoint Endpoint(SaveSettings settings)
    {
        _shelf = new SaveShelf(settings);
        var catalog = ToolCatalog.From([typeof(ToolSet)]);
        return new McpEndpoint(
            "lethal-saves",
            "1.0",
            "Reads Lethal Company's save files and writes changed copies. The saves themselves are never written. An edited copy only counts once the player puts it in the game's save folder, with the game closed.",
            catalog.List,
            (name, arguments) =>
            {
                CheckWholeNumbers(catalog, name, arguments);
                return new Answer(Write(catalog.Call(name, arguments)));
            });
    }

    /// <summary>The library that calls the tools rounds a fraction to a whole number; an edit must not guess.</summary>
    private static void CheckWholeNumbers(ToolCatalog catalog, string tool, JObject arguments)
    {
        var known = catalog.List().FirstOrDefault(t => (string?)t["name"] == tool)?["inputSchema"]?["properties"];
        foreach (var argument in arguments.Properties().Where(a => a.Value.Type != JTokenType.Null))
        {
            var schema = known?[argument.Name];
            if ((string?)schema?["type"] == "integer" && argument.Value.Type != JTokenType.Integer)
            {
                throw new ToolException($"{argument.Name} must be a whole number, not {argument.Value.ToString(Formatting.None)}");
            }
            if ((string?)schema?["items"]?["type"] == "integer" && argument.Value.Any(n => n.Type != JTokenType.Integer))
            {
                throw new ToolException($"{argument.Name} must be whole numbers, not {argument.Value.ToString(Formatting.None)}");
            }
        }
    }

    /// <summary>An answer as text, with every number as the save has it.</summary>
    private static string Write(object? answer)
    {
        var settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            Converters = [new StringEnumConverter()],
        };
        return JsonConvert.SerializeObject(answer, Formatting.None, settings);
    }

    [LiveTool("list_saves", "Every save in the save folders, and every edited copy.")]
    public static object ListSaves()
    {
        return Shelf.All()
            .Select(path => new
            {
                save = path,
                kind = SaveFile.KindOf(Path.GetFileName(path)),
                written = File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm"),
            })
            .ToList();
    }

    [LiveTool("read_save", "What a save holds: credits, quota, days left, moon, the items in the ship by number, furniture.")]
    public static object ReadSave(
        [Arg("A full path from list_saves, or the file's name when only one save has it")] string save,
        [Arg("Every key with its value, as the file has them")] bool all = false)
    {
        return SaveView.Of(SaveFile.Open(Shelf.Find(save)), all);
    }

    [LiveTool("names", "The items, furniture, upgrades, suits and moons an edit can name.")]
    public static object Names()
    {
        return new
        {
            gameVersion = GameLists.Version,
            scrap = GameLists.Items.Where(i => i.Loads && i.Scrap).Select(i => i.Name),
            equipment = GameLists.Items.Where(i => i.Loads && !i.Scrap).Select(i => i.Name),
            furniture = GameLists.Furnishings.Where(f => !f.ComesWithTheShip).Select(f => f.Name),
            moons = GameLists.Moons.Where(m => m.Loads).Select(m => m.Name),
        };
    }

    [LiveTool("edit_save", "Writes a changed copy of a ship's save into a new folder and answers with old and new values. The save itself stays as it is. When any part can't be done, nothing is written.")]
    public static object EditSave(
        [Arg("A full path from list_saves, or the file's name when only one save has it")] string save,
        [Arg("The crew's credits")] int? credits = null,
        [Arg("The profit quota")] int? quota = null,
        [Arg("How much of the quota is filled")] int? filled = null,
        [Arg("Whole days left, 0 to 3")] int? days = null,
        [Arg("The moon the ship is at, by name")] string? moon = null,
        [Arg("The seed. It decides weather and shop sales until the next landing, not the maze")] int? seed = null,
        [Arg("Items to change: {number, value, detail}. Numbers are those read_save shows. detail: shells in a shotgun, percent in a can, the name of the item in a gift")] JObject[]? setItems = null,
        [Arg("Numbers of items to take out")] int[]? removeItems = null,
        [Arg("Items to add: {item, value, detail, place}. Scrap needs a value. place is [x, y, z]; without it the item lies by the door")] JObject[]? addItems = null,
        [Arg("Furniture, upgrades and suits to buy, by name")] string[]? buy = null,
        [Arg("Furniture, upgrades and suits to take back, by name")] string[]? takeBack = null)
    {
        var edit = new ShipEdit
        {
            Credits = credits,
            Quota = quota,
            Filled = filled,
            Days = days,
            Moon = moon,
            Seed = seed,
            SetItems = setItems ?? [],
            RemoveItems = removeItems ?? [],
            AddItems = addItems ?? [],
            Buy = buy ?? [],
            TakeBack = takeBack ?? [],
        };
        return Editor.Edit(Shelf, SaveFile.Open(Shelf.Find(save)), edit);
    }
}
