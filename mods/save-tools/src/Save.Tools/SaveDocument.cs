using Live.Protocol;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Save.Tools;

/// <summary>The values of a save: each key has a type and a value, in the order of the file.</summary>
public sealed class SaveDocument
{
    public const string Whole = "int";
    public const string YesNo = "bool";
    public const string WholeList = "System.Int32[],mscorlib";
    public const string PlaceList = "UnityEngine.Vector3[],UnityEngine.CoreModule";

    private readonly JObject _root;

    private SaveDocument(JObject root)
    {
        _root = root;
    }

    public IEnumerable<string> Keys => _root.Properties().Select(p => p.Name);

    public static SaveDocument Parse(string text, string name)
    {
        try
        {
            using var reader = new JsonTextReader(new StringReader(GameText.ToJson(text))) { DateParseHandling = DateParseHandling.None };
            var root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            foreach (var entry in root.Properties())
            {
                if (entry.Value is not JObject value || value["__type"]?.Type != JTokenType.String)
                {
                    throw new ToolException($"{name} holds {entry.Name} in a form this tool doesn't know");
                }
            }
            return new SaveDocument(root);
        }
        catch (JsonException e)
        {
            throw new ToolException($"{name} doesn't hold a save's values: {e.Message}");
        }
    }

    /// <summary>The text the game's library writes for these values.</summary>
    public string Write()
    {
        return GameText.Write(_root);
    }

    public SaveDocument Copy()
    {
        return new SaveDocument((JObject)_root.DeepClone());
    }

    public bool Has(string key)
    {
        return _root.ContainsKey(key);
    }

    /// <summary>A key's value as it is in the file, or null when the save doesn't have the key.</summary>
    public JToken? Value(string key)
    {
        return _root[key]?["value"];
    }

    public string? Type(string key)
    {
        return (string?)_root[key]?["__type"];
    }

    /// <summary>A key's type and value as text, to compare two saves by.</summary>
    public string? Entry(string key)
    {
        return _root[key]?.ToString(Formatting.None);
    }

    public int? Int(string key)
    {
        return Read<int?>(key, Whole);
    }

    public bool? Bool(string key)
    {
        return Read<bool?>(key, YesNo);
    }

    /// <summary>A list of whole numbers; empty when the save doesn't have the key.</summary>
    public List<int> Ints(string key)
    {
        return Read<List<int>?>(key, WholeList) ?? [];
    }

    /// <summary>A list of places, each kept as it is in the file; empty when the save doesn't have the key.</summary>
    public List<JToken> Places(string key)
    {
        return Read<List<JToken>?>(key, PlaceList) ?? [];
    }

    public void Set(string key, string type, object value)
    {
        var token = JToken.FromObject(value);
        if (_root[key] is JObject entry)
        {
            CheckType(key, type);
            entry["value"] = token;
            return;
        }
        // The game's library writes a new key ahead of those already there.
        _root.AddFirst(new JProperty(key, new JObject { ["__type"] = type, ["value"] = token }));
    }

    public void Remove(string key)
    {
        _root.Remove(key);
    }

    private T? Read<T>(string key, string type)
    {
        if (!Has(key))
        {
            return default;
        }
        CheckType(key, type);
        try
        {
            return Value(key)!.ToObject<T>();
        }
        catch (Exception e) when (e is JsonException || e is FormatException || e is OverflowException || e is ArgumentException || e is NullReferenceException)
        {
            throw new ToolException($"The save's {key} is not a readable {type}");
        }
    }

    private void CheckType(string key, string type)
    {
        if (Type(key) != type)
        {
            throw new ToolException($"The save holds {key} as {Type(key)}, where the game writes {type}");
        }
    }
}
