using Newtonsoft.Json.Linq;
using Save.Tools;

namespace Save.Tests;

/// <summary>A folder of made-up saves and one for copies, both gone when the test is over.</summary>
public sealed class MadeUp : IDisposable
{
    /// <summary>A ship with four items: an Old phone (57), a Shotgun (30, 1 shell), a Shovel and a Gift (17) with a Mug in it.</summary>
    public const string Ship =
        """{"SomeMod":{"__type":"string","value":"{\"é\":\"a\\nb\/c \“d\” \\\/\"}"},"shipItemSaveData":{"__type":"System.Int32[],mscorlib","value":[1,41]},"shipScrapValues":{"__type":"System.Int32[],mscorlib","value":[57,30,17]},"shipGrabbableItemIDs":{"__type":"System.Int32[],mscorlib","value":[43,59,10,63]},"shipGrabbableItemPos":{"__type":"UnityEngine.Vector3[],UnityEngine.CoreModule","value":[{"x":3.34631729,"y":0.511714,"z":-15.6223125},{"x":1,"y":1E-05,"z":-9},{"x":4,"y":0.5,"z":-10},{"x":5,"y":0.5,"z":-11}]},"RandomSeed":{"__type":"int","value":79664277},"DeadlineTime":{"__type":"int","value":2186},"UnlockedShipObjects":{"__type":"System.Int32[],mscorlib","value":[0,5,20]},"LuckyFurniture":{"__type":"System.Int32[],mscorlib","value":[20]},"ShipUnlockRot_JackOLantern":{"__type":"UnityEngine.Vector3,UnityEngine.CoreModule","value":{"x":0,"y":90,"z":0}},"ShipUnlockPos_JackOLantern":{"__type":"UnityEngine.Vector3,UnityEngine.CoreModule","value":{"x":4,"y":0.5,"z":-10}},"ShipUnlockMoved_JackOLantern":{"__type":"bool","value":true},"ShipUnlockStored_JackOLantern":{"__type":"bool","value":true},"ShipUnlockStored_Teleporter":{"__type":"bool","value":false},"GroupCredits":{"__type":"int","value":603},"CurrentPlanetID":{"__type":"int","value":3},"ProfitQuota":{"__type":"int","value":436},"QuotaFulfilled":{"__type":"int","value":0},"FileGameVers":{"__type":"int","value":81}}""";

    private readonly string _root = Directory.CreateTempSubdirectory("save-tools-").FullName;

    public MadeUp()
    {
        Directory.CreateDirectory(Saves);
        Directory.CreateDirectory(Copies);
        Shelf = new SaveShelf(Settings(Saves, Copies));
    }

    public string Saves => Path.Combine(_root, "saves");

    public string Copies => Path.Combine(_root, "copies");

    public SaveShelf Shelf { get; }

    public static SaveSettings Settings(string saves, string copies)
    {
        return SaveSettings.Load(name => name switch
        {
            "LC_SAVES" => saves,
            "LC_SAVE_COPIES" => copies,
            _ => null,
        });
    }

    public SaveFile Put(string text = Ship, string name = "LCSaveFile1")
    {
        var path = Path.Combine(Saves, name);
        File.WriteAllBytes(path, PackedSave.Pack(PackedSave.NewStart(), text));
        return SaveFile.Open(path);
    }

    /// <summary>The made-up ship with one key's value replaced, or the key added.</summary>
    public SaveFile PutWith(string key, string type, object value)
    {
        var save = SaveDocument.Parse(Ship, "made up");
        save.Set(key, type, value);
        return Put(save.Write());
    }

    public (EditAnswer Answer, SaveDocument Copy) Edit(ShipEdit edit, SaveFile? file = null)
    {
        var answer = Editor.Edit(Shelf, file ?? Put(), edit);
        return (answer, SaveFile.Open(answer.Copy).Document);
    }

    public static JObject Entry(object entry)
    {
        return JObject.FromObject(entry);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }
}
