using Newtonsoft.Json.Linq;

namespace Save.Tools;

/// <summary>A key that differs between two saves. A side that doesn't have the key is null.</summary>
public sealed record SaveChange(string Key, JToken? Old, JToken? New)
{
    public static List<SaveChange> Between(SaveDocument before, SaveDocument after)
    {
        return before.Keys
            .Union(after.Keys)
            .Where(key => before.Entry(key) != after.Entry(key))
            .Select(key => new SaveChange(key, before.Value(key), after.Value(key)))
            .ToList();
    }
}
