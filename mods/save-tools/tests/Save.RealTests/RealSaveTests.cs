using Newtonsoft.Json.Linq;
using Save.Tools;

namespace Save.RealTests;

/// <summary>
/// The saves in the folders LC_SAVES names. They are only read: copies go to a folder of the test's own, gone
/// when it is over.
/// </summary>
public sealed class RealSaveTests : IDisposable
{
    private static readonly IReadOnlyList<string> Folders = SaveSettings.ReadSaves(Environment.GetEnvironmentVariable);

    private readonly string _copies = Directory.CreateTempSubdirectory("save-tools-real-").FullName;

    public static IEnumerable<TheoryDataRow<string>> Files => Folders
        .SelectMany(SaveShelf.SavesIn)
        .Select(path => new TheoryDataRow<string>(path));

    public static IEnumerable<TheoryDataRow<string>> Ships => Files.Where(f => SaveFile.Open(f.Data).Kind == SaveKind.Ship);

    public void Dispose()
    {
        Directory.Delete(_copies, recursive: true);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void WrittenBackUnchanged_IsTheSameFileByteForByte(string path)
    {
        var file = SaveFile.Open(path);
        Assert.True(file.WritesBackTheSame);
        Assert.Equal(File.ReadAllBytes(path), PackedSave.Pack(file.Start, file.Document.Write()));
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void EveryItem_IsKnown_AndLiesWhereTheGameLeavesIt(string path)
    {
        var file = SaveFile.Open(path);
        var items = ShipItems.Read(file.Document);
        var places = items
            .Select(i => new JObject { ["item"] = "Shovel", ["place"] = new JArray(i.Place["x"]!, i.Place["y"]!, i.Place["z"]!) })
            .ToArray();
        if (places.Length > 0)
        {
            Assert.Equal(items.Count * 2, ShipItems.Read(new ShipEdit { AddItems = places }.Apply(file.Document).Edited).Count);
        }
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void EachEdit_ReadsBackFromTheCopy_WithTheRestUnchanged(string path)
    {
        var before = File.ReadAllBytes(path);
        var file = SaveFile.Open(path);
        var shelf = new SaveShelf(SaveSettings.Load(name => name == "LC_SAVES" ? string.Join(';', Folders) : _copies));
        (ShipEdit Edit, string[] Keys)[] edits =
        [
            (new ShipEdit { Credits = 4321 }, ["GroupCredits"]),
            (new ShipEdit { Quota = 777 }, ["ProfitQuota"]),
            (new ShipEdit { Filled = 77 }, ["QuotaFulfilled"]),
            (new ShipEdit { Days = 1 }, ["DeadlineTime"]),
            (new ShipEdit { Moon = "8 Titan" }, ["CurrentPlanetID"]),
            (new ShipEdit { Seed = 1234 }, ["RandomSeed"]),
            (new ShipEdit { Buy = ["Television", "Loud horn"] }, ["UnlockedShipObjects"]),
            (new ShipEdit { AddItems = [JObject.Parse("""{"item":"Gold bar","value":150}"""), JObject.Parse("""{"item":"Shotgun","value":40,"detail":2}""")] }, ShipItems.Keys),
        ];
        foreach (var (edit, keys) in edits)
        {
            var copy = SaveFile.Open(Editor.Edit(shelf, file, edit).Copy).Document;
            var changed = SaveChange.Between(file.Document, copy).Select(c => c.Key);
            Assert.Equal(keys.Order(), changed.Order());
            Assert.Equal(edit.Apply(file.Document).Edited.Write(), copy.Write());
        }
        var items = ShipItems.Read(file.Document);
        if (items.Count > 0)
        {
            var copy = SaveFile.Open(Editor.Edit(shelf, file, new ShipEdit { RemoveItems = [0] }).Copy).Document;
            Assert.Equal(items.Skip(1).Select(ShipItems.Describe), ShipItems.Read(copy).Select(ShipItems.Describe));
        }
        Assert.Equal(before, File.ReadAllBytes(path));
    }
}
